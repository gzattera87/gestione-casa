using System.Globalization;

namespace Casa.Domain.Promemoria;

/// <summary>
/// Testo delle notifiche dei promemoria, in italiano. Una notifica per (membro, abitazione):
/// con una bolletta la descrive, con più bollette descrive la più urgente e conta le altre.
/// Date e importi sono formattati a mano: il backend gira senza ICU (InvariantGlobalization).
/// </summary>
public static class ComposizionePromemoria
{
    public const string TipoDati = "bollette";

    private static readonly string[] Giorni =
        ["domenica", "lunedì", "martedì", "mercoledì", "giovedì", "venerdì", "sabato"];

    public static MessaggioPush Componi(string nomeAbitazione, DateOnly oggi, IReadOnlyList<PromemoriaDovuto> promemoria)
    {
        if (promemoria.Count == 0)
        {
            throw new ArgumentException("Nessun promemoria da comporre.", nameof(promemoria));
        }

        var ordinati = promemoria
            .OrderBy(p => p.Bolletta.DataScadenza)
            .ThenBy(p => p.Bolletta.Id)
            .ToList();
        var primo = ordinati[0];
        var abitazioneId = primo.Bolletta.AbitazioneId;

        string titolo;
        var testo = Riga(primo, oggi);
        if (ordinati.Count == 1)
        {
            titolo = primo.Tipo == TipoPromemoria.Scaduta ? "Bolletta scaduta" : "Bolletta in scadenza";
        }
        else
        {
            titolo = $"{ordinati.Count} bollette da pagare";
            var altre = ordinati.Count - 1;
            testo += altre == 1 ? " e un'altra" : $" e altre {altre}";
        }

        return new MessaggioPush(
            $"{titolo} · {nomeAbitazione}",
            testo,
            new Dictionary<string, string>
            {
                ["tipo"] = TipoDati,
                ["abitazioneId"] = abitazioneId.ToString(CultureInfo.InvariantCulture),
                ["url"] = $"/tabs/bollette?abitazione={abitazioneId}",
            });
    }

    /// <summary>"Luce casa: 118,60 € entro mercoledì 20/01" / "scade oggi" / "scaduta ieri".</summary>
    public static string Riga(PromemoriaDovuto promemoria, DateOnly oggi)
    {
        var b = promemoria.Bolletta;
        var quando = promemoria.Tipo switch
        {
            TipoPromemoria.Preavviso => $"entro {GiornoEData(b.DataScadenza)}",
            TipoPromemoria.Scadenza => "scade oggi",
            _ when b.DataScadenza == oggi.AddDays(-1) => "scaduta ieri",
            _ => $"scaduta {GiornoEData(b.DataScadenza)}",
        };
        return $"{b.NomeUtenza}: {Importo(b.Importo)} {quando}";
    }

    /// <summary>"mercoledì 20/01".</summary>
    public static string GiornoEData(DateOnly data) =>
        $"{Giorni[(int)data.DayOfWeek]} {data.ToString("dd/MM", CultureInfo.InvariantCulture)}";

    /// <summary>"118,60 €", "1.234,50 €".</summary>
    public static string Importo(decimal importo)
    {
        var invariante = Math.Abs(importo).ToString("#,##0.00", CultureInfo.InvariantCulture);
        var italiano = invariante.Replace(',', '_').Replace('.', ',').Replace('_', '.');
        return $"{(importo < 0 ? "-" : "")}{italiano} €";
    }
}
