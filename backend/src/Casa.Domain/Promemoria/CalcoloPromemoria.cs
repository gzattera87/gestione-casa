namespace Casa.Domain.Promemoria;

/// <summary>Dati di una bolletta che servono al calcolo e al testo dei promemoria.</summary>
public sealed record BollettaDaRicordare(
    int Id,
    int AbitazioneId,
    string NomeUtenza,
    decimal Importo,
    DateOnly DataScadenza,
    DateOnly? DataPagamento);

/// <summary>Membro di un'abitazione con le sue preferenze di promemoria.</summary>
public sealed record MembroDaAvvisare(int UtenteId, int AbitazioneId, bool PromemoriaBollette, int GiorniPreavviso);

/// <summary>Promemoria già inviato (chiave di idempotenza).</summary>
public sealed record PromemoriaRegistrato(int BollettaId, int UtenteId, TipoPromemoria Tipo);

/// <summary>Promemoria da inviare oggi a un membro per una bolletta.</summary>
public sealed record PromemoriaDovuto(BollettaDaRicordare Bolletta, MembroDaAvvisare Membro, TipoPromemoria Tipo)
{
    public PromemoriaRegistrato Chiave => new(Bolletta.Id, Membro.UtenteId, Tipo);
}

/// <summary>
/// Regole dei promemoria delle bollette, indipendenti dall'orologio e dall'invio.
/// Per ogni membro con i promemoria attivi e ogni bolletta non pagata con importo positivo
/// della stessa abitazione:
/// <list type="bullet">
/// <item><b>Preavviso</b> se <c>DataScadenza − GiorniPreavviso ≤ oggi &lt; DataScadenza</c>
/// (con ≥ un giorno saltato si recupera il giorno dopo, senza doppioni);</item>
/// <item><b>Scadenza</b> se <c>oggi == DataScadenza</c>;</item>
/// <item><b>Scaduta</b> se <c>DataScadenza &lt; oggi ≤ DataScadenza + 7</c>, una volta sola.</item>
/// </list>
/// I tipi già inviati sono esclusi.
/// </summary>
public static class CalcoloPromemoria
{
    /// <summary>Oltre questi giorni dalla scadenza una bolletta scaduta non genera più promemoria.</summary>
    public const int GiorniFinestraScaduta = 7;

    /// <summary>Preavviso massimo ammesso: le bollette oltre questa distanza non interessano oggi.</summary>
    public const int GiorniPreavvisoMassimi = 7;

    public static IReadOnlyList<PromemoriaDovuto> Dovuti(
        DateOnly oggi,
        IEnumerable<BollettaDaRicordare> bollette,
        IEnumerable<MembroDaAvvisare> membri,
        IEnumerable<PromemoriaRegistrato> giaInviati)
    {
        var inviati = giaInviati.ToHashSet();
        var membriPerAbitazione = membri
            .Where(m => m.PromemoriaBollette)
            .ToLookup(m => m.AbitazioneId);

        var dovuti = new List<PromemoriaDovuto>();
        foreach (var bolletta in bollette.Where(b => b.DataPagamento is null && b.Importo > 0))
        {
            foreach (var membro in membriPerAbitazione[bolletta.AbitazioneId])
            {
                if (Tipo(oggi, bolletta.DataScadenza, membro.GiorniPreavviso) is { } tipo
                    && !inviati.Contains(new PromemoriaRegistrato(bolletta.Id, membro.UtenteId, tipo)))
                {
                    dovuti.Add(new PromemoriaDovuto(bolletta, membro, tipo));
                }
            }
        }
        return dovuti;
    }

    /// <summary>Il promemoria che spetta oggi a una bolletta non pagata, se ce n'è uno.</summary>
    public static TipoPromemoria? Tipo(DateOnly oggi, DateOnly scadenza, int giorniPreavviso)
    {
        if (oggi == scadenza)
        {
            return TipoPromemoria.Scadenza;
        }
        if (oggi < scadenza)
        {
            return oggi >= scadenza.AddDays(-giorniPreavviso) ? TipoPromemoria.Preavviso : null;
        }
        return oggi <= scadenza.AddDays(GiorniFinestraScaduta) ? TipoPromemoria.Scaduta : null;
    }
}
