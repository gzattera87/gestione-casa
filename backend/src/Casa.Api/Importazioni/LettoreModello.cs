using System.Globalization;
using ClosedXML.Excel;
using Casa.Domain;

namespace Casa.Api.Importazioni;

/// <summary>File non leggibile come modello: nessuna anteprima, risposta 400.</summary>
public sealed class FileNonValidoException(string messaggio) : Exception(messaggio);

/// <summary>Riga del file letta dalle celle; i campi non interpretabili sono null con il motivo in <see cref="Errori"/>.</summary>
public sealed record RigaLetta(
    int Riga,
    DateOnly? Data,
    TipoMovimento? Tipo,
    decimal? Importo,
    string? Categoria,
    string? Modalita,
    string? Fornitore,
    string? Descrizione,
    List<string> Errori);

public static class LettoreModello
{
    public const long DimensioneMassima = 1024 * 1024;

    private static readonly string[] FormatiData = ["dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd"];

    private enum Colonna { Data, Tipo, Importo, Categoria, Modalita, Fornitore, Descrizione }

    private static readonly Dictionary<string, Colonna> NomiColonne = new()
    {
        ["data"] = Colonna.Data,
        ["tipo"] = Colonna.Tipo,
        ["importo"] = Colonna.Importo,
        ["categoria"] = Colonna.Categoria,
        ["modalita di pagamento"] = Colonna.Modalita,
        ["modalita"] = Colonna.Modalita,
        ["fornitore"] = Colonna.Fornitore,
        ["descrizione"] = Colonna.Descrizione,
    };

    private static readonly Colonna[] Obbligatorie =
        [Colonna.Data, Colonna.Tipo, Colonna.Importo, Colonna.Categoria, Colonna.Modalita];

    /// <summary>Legge il foglio «Movimenti» (o il primo) dal contenuto di un file .xlsx.</summary>
    public static List<RigaLetta> Leggi(Stream contenuto)
    {
        XLWorkbook cartella;
        try
        {
            cartella = new XLWorkbook(contenuto);
        }
        catch (Exception)
        {
            throw new FileNonValidoException("Il file non è un documento Excel (.xlsx) valido.");
        }

        using (cartella)
        {
            var foglio = cartella.Worksheets.FirstOrDefault(
                    f => string.Equals(f.Name, GeneratoreModello.FoglioMovimenti, StringComparison.OrdinalIgnoreCase))
                ?? cartella.Worksheets.FirstOrDefault()
                ?? throw new FileNonValidoException("Il file non contiene fogli.");

            var colonne = TrovaColonne(foglio);
            var ultimaRiga = foglio.LastRowUsed(XLCellsUsedOptions.Contents)?.RowNumber() ?? 1;
            if (ultimaRiga - 1 > GeneratoreModello.RigheMassime)
            {
                throw new FileNonValidoException(
                    $"Il file ha più di {GeneratoreModello.RigheMassime} righe: dividilo in più file.");
            }

            var righe = new List<RigaLetta>();
            for (var numero = 2; numero <= ultimaRiga; numero++)
            {
                var riga = LeggiRiga(foglio, numero, colonne);
                if (riga is not null)
                {
                    righe.Add(riga);
                }
            }
            return righe;
        }
    }

    private static Dictionary<Colonna, int> TrovaColonne(IXLWorksheet foglio)
    {
        var colonne = new Dictionary<Colonna, int>();
        var ultima = foglio.Row(1).LastCellUsed(XLCellsUsedOptions.Contents)?.Address.ColumnNumber ?? 0;
        for (var c = 1; c <= ultima; c++)
        {
            var nome = NormalizzaIntestazione(foglio.Cell(1, c).GetFormattedString());
            if (NomiColonne.TryGetValue(nome, out var colonna))
            {
                colonne.TryAdd(colonna, c);
            }
        }

        var mancanti = Obbligatorie.Where(c => !colonne.ContainsKey(c)).ToList();
        if (mancanti.Count > 0)
        {
            var elenco = string.Join(", ", mancanti.Select(NomeVisibile));
            throw new FileNonValidoException(
                $"Colonne mancanti nella prima riga: {elenco}. Usa il modello scaricato dall'app.");
        }
        return colonne;
    }

    private static string NomeVisibile(Colonna colonna) => colonna switch
    {
        Colonna.Modalita => "Modalità di pagamento",
        _ => colonna.ToString(),
    };

    private static string NormalizzaIntestazione(string testo) =>
        testo.Trim().ToLowerInvariant().Replace('à', 'a');

    private static RigaLetta? LeggiRiga(IXLWorksheet foglio, int numero, Dictionary<Colonna, int> colonne)
    {
        IXLCell? Cella(Colonna colonna) => colonne.TryGetValue(colonna, out var c) ? foglio.Cell(numero, c) : null;

        if (colonne.Values.All(c => foglio.Cell(numero, c).IsEmpty(XLCellsUsedOptions.Contents)))
        {
            return null;
        }

        var errori = new List<string>();
        var data = LeggiData(Cella(Colonna.Data), errori);
        var tipo = LeggiTipo(Cella(Colonna.Tipo), errori);
        var importo = LeggiImporto(Cella(Colonna.Importo), errori);

        return new RigaLetta(
            numero,
            data,
            tipo,
            importo,
            Testo(Cella(Colonna.Categoria), errori, "Categoria"),
            Testo(Cella(Colonna.Modalita), errori, "Modalità di pagamento"),
            Testo(Cella(Colonna.Fornitore), errori, "Fornitore"),
            Testo(Cella(Colonna.Descrizione), errori, "Descrizione"),
            errori);
    }

    private static string? Testo(IXLCell? cella, List<string> errori, string campo)
    {
        if (cella is null || cella.IsEmpty(XLCellsUsedOptions.Contents))
        {
            return null;
        }
        if (cella.Value.IsError)
        {
            errori.Add($"{campo}: la cella contiene un errore di Excel.");
            return null;
        }
        var testo = cella.GetFormattedString().Trim();
        return testo.Length == 0 ? null : testo;
    }

    private static DateOnly? LeggiData(IXLCell? cella, List<string> errori)
    {
        if (cella is null || cella.IsEmpty(XLCellsUsedOptions.Contents))
        {
            errori.Add("La data è obbligatoria.");
            return null;
        }

        var valore = cella.Value;
        if (valore.IsError)
        {
            errori.Add("Data: la cella contiene un errore di Excel.");
            return null;
        }
        if (valore.IsDateTime)
        {
            return DateOnly.FromDateTime(valore.GetDateTime());
        }
        if (valore.IsNumber && valore.GetNumber() is >= 1 and < 2958466)
        {
            return DateOnly.FromDateTime(DateTime.FromOADate(Math.Floor(valore.GetNumber())));
        }
        if (valore.IsText
            && DateOnly.TryParseExact(valore.GetText().Trim(), FormatiData, CultureInfo.InvariantCulture, DateTimeStyles.None, out var data))
        {
            return data;
        }

        errori.Add("La data non è valida: usa una data di Excel o il formato gg/mm/aaaa.");
        return null;
    }

    private static TipoMovimento? LeggiTipo(IXLCell? cella, List<string> errori)
    {
        if (cella is null || cella.IsEmpty(XLCellsUsedOptions.Contents))
        {
            errori.Add("Il tipo è obbligatorio: Entrata o Uscita.");
            return null;
        }

        var testo = cella.Value.IsError ? "" : cella.GetFormattedString().Trim();
        if (string.Equals(testo, GeneratoreModello.TipoEntrata, StringComparison.OrdinalIgnoreCase))
        {
            return TipoMovimento.Entrata;
        }
        if (string.Equals(testo, GeneratoreModello.TipoUscita, StringComparison.OrdinalIgnoreCase))
        {
            return TipoMovimento.Uscita;
        }

        errori.Add("Il tipo non è valido: usa Entrata o Uscita.");
        return null;
    }

    private static decimal? LeggiImporto(IXLCell? cella, List<string> errori)
    {
        if (cella is null || cella.IsEmpty(XLCellsUsedOptions.Contents))
        {
            errori.Add("L'importo è obbligatorio.");
            return null;
        }

        var valore = cella.Value;
        if (valore.IsNumber)
        {
            // Passando dal testo si evita il rumore binario di un double (12,34 → 12,3399999…).
            return decimal.Parse(
                valore.GetNumber().ToString("R", CultureInfo.InvariantCulture),
                NumberStyles.Float,
                CultureInfo.InvariantCulture);
        }
        if (valore.IsText && InterpretaImporto(valore.GetText()) is { } importo)
        {
            return importo;
        }

        errori.Add("L'importo non è valido: usa un numero (es. 1.234,50).");
        return null;
    }

    /// <summary>Testo con «,» decimale e «.» migliaia; con soli punti, un punto seguito da 1-2 cifre è un decimale.</summary>
    public static decimal? InterpretaImporto(string testo)
    {
        var t = testo.Replace("€", "").Replace(" ", "").Replace(" ", "").Trim();
        if (t.Length == 0)
        {
            return null;
        }

        if (t.Contains(','))
        {
            if (t.Count(c => c == ',') > 1)
            {
                return null;
            }
            t = t.Replace(".", "").Replace(',', '.');
        }
        else if (t.Count(c => c == '.') > 1)
        {
            t = t.Replace(".", "");
        }
        else if (t.Contains('.') && t.Length - t.IndexOf('.') - 1 == 3)
        {
            t = t.Replace(".", "");
        }

        return decimal.TryParse(t, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var importo)
            ? importo
            : null;
    }
}
