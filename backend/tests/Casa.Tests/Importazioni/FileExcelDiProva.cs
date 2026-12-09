using ClosedXML.Excel;

namespace Casa.Tests.Importazioni;

/// <summary>Costruisce in memoria file .xlsx nel formato del modello.</summary>
public static class FileExcelDiProva
{
    public static readonly string[] Intestazioni =
        ["Data", "Tipo", "Importo", "Categoria", "Modalità di pagamento", "Fornitore", "Descrizione"];

    /// <summary>Ogni riga ha i sette valori in ordine: DateTime/string/double/null per le celle.</summary>
    public static byte[] Crea(IEnumerable<object?[]> righe, string[]? intestazioni = null, string foglio = "Movimenti")
    {
        using var cartella = new XLWorkbook();
        var ws = cartella.Worksheets.Add(foglio);
        var titoli = intestazioni ?? Intestazioni;
        for (var c = 0; c < titoli.Length; c++)
        {
            ws.Cell(1, c + 1).Value = titoli[c];
        }

        var r = 2;
        foreach (var riga in righe)
        {
            for (var c = 0; c < riga.Length; c++)
            {
                switch (riga[c])
                {
                    case null: break;
                    case DateTime d: ws.Cell(r, c + 1).Value = d; break;
                    case double n: ws.Cell(r, c + 1).Value = n; break;
                    case int i: ws.Cell(r, c + 1).Value = i; break;
                    case decimal m: ws.Cell(r, c + 1).Value = m; break;
                    default: ws.Cell(r, c + 1).Value = riga[c]!.ToString(); break;
                }
            }
            r++;
        }

        using var flusso = new MemoryStream();
        cartella.SaveAs(flusso);
        return flusso.ToArray();
    }

    public static object?[] Uscita(DateTime data, double importo, string categoria, string modalita, string? fornitore = null, string? descrizione = null) =>
        [data, "Uscita", importo, categoria, modalita, fornitore, descrizione];
}
