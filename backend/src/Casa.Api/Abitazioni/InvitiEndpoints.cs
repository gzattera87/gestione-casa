using Casa.Api.Comune;
using Casa.Domain;
using Casa.Domain.Contesto;
using Casa.Infrastructure;
using Casa.Infrastructure.Abitazioni;
using Casa.Infrastructure.Ripartizione;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Abitazioni;

public sealed record InvitoDto(
    int Id,
    RuoloAbitazione Ruolo,
    string Link,
    DateTimeOffset ScadeIl,
    string CreatoDaNome,
    DateTimeOffset CreatoIl);

public sealed record InvitoRichiesta(RuoloAbitazione Ruolo);

public sealed class InvitoRichiestaValidator : AbstractValidator<InvitoRichiesta>
{
    public InvitoRichiestaValidator() => RuleFor(r => r.Ruolo).IsInEnum();
}

/// <summary>Anteprima di un invito valido, mostrata a chi apre il link prima di accettare.</summary>
public sealed record AnteprimaInvitoDto(
    int AbitazioneId,
    string AbitazioneNome,
    string InvitanteNome,
    RuoloAbitazione Ruolo,
    DateTimeOffset ScadeIl,
    bool GiaMembro);

public sealed record InvitoAccettatoDto(int AbitazioneId);

/// <summary>
/// Inviti tramite link. Sotto /api/v1/abitazioni/{abitazioneId}/inviti l'Amministratore li
/// genera, elenca e revoca; /api/v1/inviti/{codice} (fuori dal gruppo abitazione, perché
/// chi accetta non è ancora membro) mostra l'anteprima e accetta, con rate limiting.
/// </summary>
public sealed class InvitiEndpoints : IModuloAbitazione
{
    public const string PoliticaRateLimiting = "inviti";

    public void Map(RouteGroupBuilder abitazione)
    {
        var inviti = abitazione.MapGroup("/inviti").WithTags("Inviti");

        inviti.MapGet("/", Elenco).RichiedeAmministratore().WithName("GetInviti");
        inviti.MapPost("/", Genera).RichiedeAmministratore().Valida<InvitoRichiesta>();
        inviti.MapDelete("/{invitoId:int}", Revoca).RichiedeAmministratore();
    }

    public static RouteGroupBuilder MapInvitiPubblici(RouteGroupBuilder v1)
    {
        var inviti = v1.MapGroup("/inviti/{codice}")
            .WithTags("Inviti")
            .RequireRateLimiting(PoliticaRateLimiting);

        inviti.MapGet("/", Anteprima).WithName("GetAnteprimaInvito");
        inviti.MapPost("/accetta", Accetta);
        return v1;
    }

    private static async Task<Ok<List<InvitoDto>>> Elenco(
        CasaDbContext db, LinkInviti link, TimeProvider tempo, HttpContext http, CancellationToken ct)
    {
        var adesso = tempo.GetUtcNow();
        var attivi = await db.InvitiAbitazione.AsNoTracking()
            .Where(i => i.UsatoIl == null && i.RevocatoIl == null && i.ScadeIl > adesso)
            .OrderByDescending(i => i.CreatoIl)
            .ThenByDescending(i => i.Id)
            .Select(i => new
            {
                i.Id,
                i.Ruolo,
                i.Codice,
                i.ScadeIl,
                CreatoDa = i.CreatoDa.NomeVisualizzato ?? i.CreatoDa.Email,
                i.CreatoIl,
            })
            .ToListAsync(ct);

        return TypedResults.Ok(attivi
            .Select(i => new InvitoDto(i.Id, i.Ruolo, link.Per(http, i.Codice), i.ScadeIl, i.CreatoDa, i.CreatoIl))
            .ToList());
    }

    private static async Task<Created<InvitoDto>> Genera(
        CasaDbContext db,
        IUtenteCorrente utenteCorrente,
        LinkInviti link,
        TimeProvider tempo,
        HttpContext http,
        InvitoRichiesta richiesta,
        CancellationToken ct)
    {
        var invito = new InvitoAbitazione
        {
            Codice = GeneratoreCodici.Nuovo(),
            Ruolo = richiesta.Ruolo,
            CreatoDaUtenteId = utenteCorrente.Id,
            ScadeIl = tempo.GetUtcNow() + InvitoAbitazione.Validita,
        };
        db.InvitiAbitazione.Add(invito);
        await db.SaveChangesAsync(ct);

        var creatoDa = await db.Utenti.AsNoTracking()
            .Where(u => u.Id == invito.CreatoDaUtenteId)
            .Select(u => u.NomeVisualizzato ?? u.Email)
            .SingleAsync(ct);
        var dto = new InvitoDto(invito.Id, invito.Ruolo, link.Per(http, invito.Codice), invito.ScadeIl, creatoDa, invito.CreatoIl);
        return TypedResults.Created($"/api/v1/inviti/{invito.Codice}", dto);
    }

    /// <summary>Revoca un invito non ancora usato; revocare di nuovo non ha effetto.</summary>
    private static async Task<Results<NoContent, ProblemHttpResult>> Revoca(
        CasaDbContext db, TimeProvider tempo, int invitoId, CancellationToken ct)
    {
        var invito = await db.InvitiAbitazione.SingleOrDefaultAsync(i => i.Id == invitoId, ct);
        if (invito is null)
        {
            return Problemi.NonTrovato("Invito non trovato");
        }
        if (invito.UsatoIl is not null)
        {
            return Problemi.Conflitto("L'invito è già stato usato.");
        }

        invito.RevocatoIl ??= tempo.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<AnteprimaInvitoDto>, ProblemHttpResult>> Anteprima(
        CasaDbContext db, IUtenteCorrente utenteCorrente, TimeProvider tempo, string codice, CancellationToken ct)
    {
        var utenteId = utenteCorrente.Id;
        var adesso = tempo.GetUtcNow();
        var anteprima = await InvitiValidi(db, codice, adesso)
            .Select(i => new AnteprimaInvitoDto(
                i.AbitazioneId,
                i.Abitazione.Nome,
                i.CreatoDa.NomeVisualizzato ?? i.CreatoDa.Email,
                i.Ruolo,
                i.ScadeIl,
                i.Abitazione.Membri.Any(m => m.UtenteId == utenteId)))
            .SingleOrDefaultAsync(ct);

        return anteprima is null ? NonValido() : TypedResults.Ok(anteprima);
    }

    /// <summary>
    /// Accetta l'invito: crea il membro con il ruolo dell'invito e segna l'invito come usato,
    /// nella stessa transazione. Chi è già membro riceve 200 e l'invito resta utilizzabile.
    /// </summary>
    private static async Task<Results<Ok<InvitoAccettatoDto>, ProblemHttpResult>> Accetta(
        CasaDbContext db, IUtenteCorrente utenteCorrente, TimeProvider tempo, string codice, CancellationToken ct)
    {
        var utenteId = utenteCorrente.Id;
        var adesso = tempo.GetUtcNow();
        var invito = await InvitiValidi(db, codice, adesso)
            .Select(i => new
            {
                i.Id,
                i.AbitazioneId,
                i.Ruolo,
                GiaMembro = i.Abitazione.Membri.Any(m => m.UtenteId == utenteId),
            })
            .SingleOrDefaultAsync(ct);

        if (invito is null)
        {
            return NonValido();
        }
        var accettato = TypedResults.Ok(new InvitoAccettatoDto(invito.AbitazioneId));
        if (invito.GiaMembro)
        {
            return accettato;
        }

        await using var transazione = await db.Database.BeginTransactionAsync(ct);

        // Aggiornamento condizionato: con due accettazioni concorrenti, solo una trova l'invito ancora valido.
        var segnati = await db.InvitiAbitazione.IgnoreQueryFilters()
            .Where(i => i.Id == invito.Id && i.UsatoIl == null && i.RevocatoIl == null && i.ScadeIl > adesso)
            .ExecuteUpdateAsync(s => s
                .SetProperty(i => i.UsatoDaUtenteId, utenteId)
                .SetProperty(i => i.UsatoIl, adesso)
                .SetProperty(i => i.ModificatoIl, adesso), ct);
        if (segnati == 0)
        {
            return NonValido();
        }

        db.MembriAbitazione.Add(new MembroAbitazione
        {
            AbitazioneId = invito.AbitazioneId,
            UtenteId = utenteId,
            Ruolo = invito.Ruolo,
        });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsViolazioneUnicita())
        {
            // Nel frattempo è diventato membro con un'altra richiesta: l'invito non si consuma.
            return accettato;
        }
        await PesiMembri.AggiungiMembroAsync(db, invito.AbitazioneId, utenteId, ct);

        await transazione.CommitAsync(ct);
        return accettato;
    }

    /// <summary>Inviti validi con quel codice, di qualunque abitazione (chi li apre non ne è membro).</summary>
    private static IQueryable<InvitoAbitazione> InvitiValidi(CasaDbContext db, string codice, DateTimeOffset adesso) =>
        db.InvitiAbitazione.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(i => i.Codice == codice && i.UsatoIl == null && i.RevocatoIl == null && i.ScadeIl > adesso);

    private static ProblemHttpResult NonValido() =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status410Gone,
            title: "Invito non più valido",
            detail: "L'invito è scaduto, è stato revocato o è già stato usato. Chiedi un nuovo link a chi ti ha invitato.");
}
