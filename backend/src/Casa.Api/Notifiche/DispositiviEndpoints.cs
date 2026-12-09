using Casa.Api.Comune;
using Casa.Domain;
using Casa.Domain.Contesto;
using Casa.Domain.Promemoria;
using Casa.Infrastructure;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Notifiche;

public sealed record DispositivoRichiesta(string Token, PiattaformaPush Piattaforma, string? Descrizione = null);

public sealed record RimozioneDispositivoRichiesta(string Token);

/// <summary>Dispositivo nell'elenco: il token non viene mai restituito.</summary>
public sealed record DispositivoDto(int Id, PiattaformaPush Piattaforma, string? Descrizione, DateTimeOffset UltimoUsoIl);

public sealed record EsitoProvaDto(int Inviati, int Falliti);

public sealed class DispositivoRichiestaValidator : AbstractValidator<DispositivoRichiesta>
{
    public DispositivoRichiestaValidator()
    {
        RuleFor(r => r.Token).NotEmpty().MaximumLength(DispositivoNotifiche.LunghezzaToken);
        RuleFor(r => r.Piattaforma).IsInEnum();
        RuleFor(r => r.Descrizione).MaximumLength(DispositivoNotifiche.LunghezzaDescrizione);
    }
}

public sealed class RimozioneDispositivoRichiestaValidator : AbstractValidator<RimozioneDispositivoRichiesta>
{
    public RimozioneDispositivoRichiestaValidator() =>
        RuleFor(r => r.Token).NotEmpty().MaximumLength(DispositivoNotifiche.LunghezzaToken);
}

/// <summary>
/// /api/v1/me/dispositivi: dispositivi dell'utente corrente per le notifiche push.
/// Il token viaggia solo nel body, mai nell'URL (finirebbe nei log).
/// </summary>
public static class DispositiviEndpoints
{
    public static RouteGroupBuilder MapDispositivi(this RouteGroupBuilder v1)
    {
        var dispositivi = v1.MapGroup("/me/dispositivi").WithTags("Notifiche");

        dispositivi.MapGet("/", Elenco).WithName("GetDispositivi");
        dispositivi.MapPost("/", Registra).Valida<DispositivoRichiesta>();
        dispositivi.MapPost("/rimozione", Rimuovi).Valida<RimozioneDispositivoRichiesta>();
        dispositivi.MapDelete("/{id:int}", Elimina);
        dispositivi.MapPost("/prova", Prova);

        return dispositivi;
    }

    public static readonly MessaggioPush MessaggioProva = new(
        "Casa",
        "Le notifiche di Casa funzionano",
        new Dictionary<string, string> { ["tipo"] = "prova", ["url"] = "/tabs/impostazioni" });

    /// <summary>Notifica di prova a tutti i dispositivi dell'utente; i token rifiutati da FCM sono rimossi.</summary>
    private static async Task<Ok<EsitoProvaDto>> Prova(
        CasaDbContext db, IUtenteCorrente utente, INotificatorePush notificatore, EsecuzionePromemoria esecuzione, CancellationToken ct)
    {
        var utenteId = utente.Id;
        var token = await db.DispositiviNotifiche.AsNoTracking()
            .Where(d => d.UtenteId == utenteId)
            .Select(d => d.Token)
            .ToListAsync(ct);
        if (token.Count == 0)
        {
            return TypedResults.Ok(new EsitoProvaDto(0, 0));
        }

        var esiti = await notificatore.InviaAsync(token, MessaggioProva, ct);
        await esecuzione.RimuoviTokenAsync(
            esiti.Where(e => e.Esito == EsitoToken.NonValido).Select(e => e.Token).ToList(), ct);

        var inviati = esiti.Count(e => e.Esito == EsitoToken.Inviato);
        return TypedResults.Ok(new EsitoProvaDto(inviati, esiti.Count - inviati));
    }

    private static async Task<Ok<List<DispositivoDto>>> Elenco(
        CasaDbContext db, IUtenteCorrente utente, CancellationToken ct)
    {
        var utenteId = utente.Id;
        var elenco = await db.DispositiviNotifiche.AsNoTracking()
            .Where(d => d.UtenteId == utenteId)
            .OrderByDescending(d => d.UltimoUsoIl)
            .ThenBy(d => d.Id)
            .Select(d => new DispositivoDto(d.Id, d.Piattaforma, d.Descrizione, d.UltimoUsoIl))
            .ToListAsync(ct);
        return TypedResults.Ok(elenco);
    }

    /// <summary>
    /// Registra o rinnova il token. Se era di un altro utente (stesso telefono, altro account)
    /// passa all'utente corrente: il dispositivo riceve solo le notifiche di chi l'ha registrato per ultimo.
    /// </summary>
    private static async Task<NoContent> Registra(
        CasaDbContext db, IUtenteCorrente utente, TimeProvider timeProvider, DispositivoRichiesta richiesta, CancellationToken ct)
    {
        try
        {
            await RegistraAsync(db, utente.Id, timeProvider.GetUtcNow(), richiesta, ct);
        }
        catch (DbUpdateException ex) when (ex.IsViolazioneUnicita())
        {
            // Due registrazioni concorrenti dello stesso token: l'altra l'ha appena inserito, qui lo si aggiorna.
            db.ChangeTracker.Clear();
            await RegistraAsync(db, utente.Id, timeProvider.GetUtcNow(), richiesta, ct);
        }
        return TypedResults.NoContent();
    }

    private static async Task RegistraAsync(
        CasaDbContext db, int utenteId, DateTimeOffset adesso, DispositivoRichiesta richiesta, CancellationToken ct)
    {
        var dispositivo = await db.DispositiviNotifiche.SingleOrDefaultAsync(d => d.Token == richiesta.Token, ct);
        if (dispositivo is null)
        {
            dispositivo = new DispositivoNotifiche { Token = richiesta.Token };
            db.DispositiviNotifiche.Add(dispositivo);
        }

        dispositivo.UtenteId = utenteId;
        dispositivo.Piattaforma = richiesta.Piattaforma;
        dispositivo.Descrizione = string.IsNullOrWhiteSpace(richiesta.Descrizione) ? null : richiesta.Descrizione.Trim();
        dispositivo.UltimoUsoIl = adesso;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Disattivazione o logout: rimuove il token se è dell'utente corrente; 204 anche se non esiste.</summary>
    private static async Task<NoContent> Rimuovi(
        CasaDbContext db, IUtenteCorrente utente, RimozioneDispositivoRichiesta richiesta, CancellationToken ct)
    {
        var utenteId = utente.Id;
        await db.DispositiviNotifiche
            .Where(d => d.Token == richiesta.Token && d.UtenteId == utenteId)
            .ExecuteDeleteAsync(ct);
        return TypedResults.NoContent();
    }

    /// <summary>Rimozione di un dispositivo dall'elenco delle Impostazioni; di un altro utente → 404.</summary>
    private static async Task<Results<NoContent, ProblemHttpResult>> Elimina(
        CasaDbContext db, IUtenteCorrente utente, int id, CancellationToken ct)
    {
        var utenteId = utente.Id;
        var eliminati = await db.DispositiviNotifiche
            .Where(d => d.Id == id && d.UtenteId == utenteId)
            .ExecuteDeleteAsync(ct);
        return eliminati == 0 ? Problemi.NonTrovato("Dispositivo non trovato") : TypedResults.NoContent();
    }
}
