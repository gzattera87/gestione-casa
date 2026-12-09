using Casa.Api.Comune;
using Casa.Domain;
using Casa.Domain.Promemoria;
using Casa.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Notifiche;

/// <summary>Esito dell'esecuzione giornaliera.</summary>
/// <param name="Abitazioni">Abitazioni con bollette non pagate vicine alla scadenza.</param>
/// <param name="Notifiche">Notifiche (una per membro e abitazione) arrivate ad almeno un dispositivo.</param>
/// <param name="TokenRimossi">Dispositivi eliminati: token rifiutati da FCM o non rinnovati da troppo tempo.</param>
public sealed record RiepilogoPromemoria(int Abitazioni, int Notifiche, int TokenRimossi);

/// <summary>
/// Esecuzione giornaliera dei promemoria delle bollette, su tutte le abitazioni: calcola i promemoria
/// dovuti (<see cref="CalcoloPromemoria"/>), li raggruppa in una notifica per (membro, abitazione),
/// la invia a tutti i dispositivi del membro e la registra in <see cref="PromemoriaInviato"/>.
/// <para>
/// Idempotente anche con esecuzioni concorrenti: le righe di registro sono inserite <i>prima</i>
/// dell'invio (l'indice UNIQUE fa da prenotazione) e cancellate se nessun dispositivo ha ricevuto.
/// Lavora fuori da un'abitazione corrente: ogni query filtra esplicitamente per abitazione.
/// </para>
/// </summary>
public sealed class EsecuzionePromemoria(
    CasaDbContext db,
    INotificatorePush notificatore,
    TimeProvider timeProvider,
    ILogger<EsecuzionePromemoria> logger)
{
    public async Task<RiepilogoPromemoria> EseguiAsync(CancellationToken ct)
    {
        var oggi = Calendario.OggiItalia(timeProvider);
        var tokenRimossi = await PulisciDispositiviInattiviAsync(ct);

        var dal = oggi.AddDays(-CalcoloPromemoria.GiorniFinestraScaduta);
        var al = oggi.AddDays(CalcoloPromemoria.GiorniPreavvisoMassimi);
        var bollette = await db.Bollette.IgnoreQueryFilters().AsNoTracking()
            .Where(b => b.DataPagamento == null && b.Importo > 0 && b.DataScadenza >= dal && b.DataScadenza <= al)
            .Select(b => new BollettaDaRicordare(b.Id, b.AbitazioneId, b.Utenza.Nome, b.Importo, b.DataScadenza, b.DataPagamento))
            .ToListAsync(ct);

        var notifiche = 0;
        var abitazioni = bollette.GroupBy(b => b.AbitazioneId).ToList();
        foreach (var abitazione in abitazioni)
        {
            var (inviate, rimossi) = await EseguiAbitazioneAsync(abitazione.Key, oggi, abitazione.ToList(), ct);
            notifiche += inviate;
            tokenRimossi += rimossi;
        }

        logger.LogInformation(
            "Promemoria del {Oggi}: {Abitazioni} abitazioni, {Notifiche} notifiche, {TokenRimossi} dispositivi rimossi",
            oggi, abitazioni.Count, notifiche, tokenRimossi);
        return new RiepilogoPromemoria(abitazioni.Count, notifiche, tokenRimossi);
    }

    private async Task<(int Notifiche, int TokenRimossi)> EseguiAbitazioneAsync(
        int abitazioneId, DateOnly oggi, List<BollettaDaRicordare> bollette, CancellationToken ct)
    {
        // Solo i membri attuali con promemoria attivi e almeno un dispositivo.
        var membri = await db.MembriAbitazione.AsNoTracking()
            .Where(m => m.AbitazioneId == abitazioneId && m.PromemoriaBollette)
            .Where(m => db.DispositiviNotifiche.Any(d => d.UtenteId == m.UtenteId))
            .Select(m => new MembroDaAvvisare(m.UtenteId, m.AbitazioneId, m.PromemoriaBollette, m.GiorniPreavvisoBollette))
            .ToListAsync(ct);
        if (membri.Count == 0)
        {
            return (0, 0);
        }

        var bolletteIds = bollette.Select(b => b.Id).ToList();
        var giaInviati = await db.PromemoriaInviati.AsNoTracking()
            .Where(p => p.AbitazioneId == abitazioneId && bolletteIds.Contains(p.BollettaId))
            .Select(p => new PromemoriaRegistrato(p.BollettaId, p.UtenteId, p.Tipo))
            .ToListAsync(ct);

        var dovuti = CalcoloPromemoria.Dovuti(oggi, bollette, membri, giaInviati);
        if (dovuti.Count == 0)
        {
            return (0, 0);
        }

        var nome = await db.Abitazioni.AsNoTracking()
            .Where(a => a.Id == abitazioneId)
            .Select(a => a.Nome)
            .SingleAsync(ct);

        var notifiche = 0;
        var tokenRimossi = 0;
        foreach (var perMembro in dovuti.GroupBy(d => d.Membro.UtenteId))
        {
            var promemoria = perMembro.ToList();
            var esito = await InviaAMembroAsync(abitazioneId, perMembro.Key, nome, oggi, promemoria, ct);
            notifiche += esito.Inviata ? 1 : 0;
            tokenRimossi += esito.TokenRimossi;
        }
        return (notifiche, tokenRimossi);
    }

    private async Task<(bool Inviata, int TokenRimossi)> InviaAMembroAsync(
        int abitazioneId, int utenteId, string nomeAbitazione, DateOnly oggi, List<PromemoriaDovuto> promemoria, CancellationToken ct)
    {
        var righe = await PrenotaAsync(abitazioneId, utenteId, promemoria, ct);
        if (righe is null)
        {
            // Un'altra esecuzione li sta già inviando.
            return (false, 0);
        }

        var token = await db.DispositiviNotifiche.AsNoTracking()
            .Where(d => d.UtenteId == utenteId)
            .Select(d => d.Token)
            .ToListAsync(ct);

        IReadOnlyList<EsitoInvio> esiti;
        try
        {
            esiti = token.Count == 0
                ? []
                : await notificatore.InviaAsync(token, ComposizionePromemoria.Componi(nomeAbitazione, oggi, promemoria), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Invio dei promemoria all'utente {UtenteId} non riuscito", utenteId);
            esiti = [];
        }

        var nonValidi = esiti.Where(e => e.Esito == EsitoToken.NonValido).Select(e => e.Token).ToList();
        var rimossi = await RimuoviTokenAsync(nonValidi, ct);

        var inviata = esiti.Any(e => e.Esito == EsitoToken.Inviato);
        if (!inviata)
        {
            // Nessun dispositivo ha ricevuto: la prenotazione si annulla, si riprova alla prossima esecuzione.
            db.PromemoriaInviati.RemoveRange(righe);
            await db.SaveChangesAsync(ct);
        }
        db.ChangeTracker.Clear();
        return (inviata, rimossi);
    }

    /// <summary>Inserisce le righe di registro; null se un'esecuzione concorrente le ha già inserite.</summary>
    private async Task<List<PromemoriaInviato>?> PrenotaAsync(
        int abitazioneId, int utenteId, List<PromemoriaDovuto> promemoria, CancellationToken ct)
    {
        var adesso = timeProvider.GetUtcNow();
        var righe = promemoria
            .Select(p => new PromemoriaInviato
            {
                AbitazioneId = abitazioneId,
                BollettaId = p.Bolletta.Id,
                UtenteId = utenteId,
                Tipo = p.Tipo,
                InviatoIl = adesso,
            })
            .ToList();
        db.PromemoriaInviati.AddRange(righe);
        try
        {
            await db.SaveChangesAsync(ct);
            return righe;
        }
        catch (DbUpdateException ex) when (ex.IsViolazioneUnicita())
        {
            db.ChangeTracker.Clear();
            return null;
        }
    }

    /// <summary>Elimina i dispositivi con token rifiutati da FCM.</summary>
    public async Task<int> RimuoviTokenAsync(IReadOnlyCollection<string> token, CancellationToken ct) =>
        token.Count == 0
            ? 0
            : await db.DispositiviNotifiche.Where(d => token.Contains(d.Token)).ExecuteDeleteAsync(ct);

    private Task<int> PulisciDispositiviInattiviAsync(CancellationToken ct)
    {
        var limite = timeProvider.GetUtcNow().AddDays(-DispositivoNotifiche.GiorniInattivitaMassima);
        return db.DispositiviNotifiche.Where(d => d.UltimoUsoIl < limite).ExecuteDeleteAsync(ct);
    }
}
