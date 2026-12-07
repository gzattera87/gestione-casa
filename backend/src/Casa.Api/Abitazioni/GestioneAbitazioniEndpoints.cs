using Casa.Api.Comune;
using Casa.Domain;
using Casa.Domain.Contesto;
using Casa.Infrastructure;
using Casa.Infrastructure.Abitazioni;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Abitazioni;

public sealed record AbitazioneDto(int Id, string Nome, string? Indirizzo, RuoloAbitazione Ruolo, int NumeroMembri);

public sealed record AbitazioneRichiesta(string Nome, string? Indirizzo = null);

public sealed class AbitazioneRichiestaValidator : AbstractValidator<AbitazioneRichiesta>
{
    public AbitazioneRichiestaValidator()
    {
        RuleFor(r => r.Nome)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Il nome è obbligatorio.")
            .MaximumLength(Abitazione.LunghezzaNome);
        RuleFor(r => r.Indirizzo).MaximumLength(Abitazione.LunghezzaIndirizzo);
    }
}

/// <summary>
/// POST /api/v1/abitazioni (fuori dal gruppo: chi crea non è ancora membro) e, sotto
/// /api/v1/abitazioni/{abitazioneId}, dettaglio, modifica ed eliminazione.
/// </summary>
public sealed class GestioneAbitazioniEndpoints : IModuloAbitazione
{
    public static RouteGroupBuilder MapCreaAbitazione(RouteGroupBuilder v1)
    {
        v1.MapPost("/abitazioni", Crea).Valida<AbitazioneRichiesta>().WithTags("Abitazioni");
        return v1;
    }

    public void Map(RouteGroupBuilder abitazione)
    {
        abitazione.MapGet("/", Dettaglio).WithName("GetAbitazione").WithTags("Abitazioni");
        abitazione.MapPut("/", Modifica)
            .RichiedeAmministratore()
            .Valida<AbitazioneRichiesta>()
            .WithTags("Abitazioni");
        abitazione.MapDelete("/", Elimina).RichiedeAmministratore().WithTags("Abitazioni");
    }

    /// <summary>Crea l'abitazione: chi la crea ne è Amministratore e riceve i dati iniziali.</summary>
    private static async Task<Created<AbitazioneDto>> Crea(
        CasaDbContext db,
        CreazioneAbitazione creazione,
        IUtenteCorrente utenteCorrente,
        AbitazioneRichiesta richiesta,
        CancellationToken ct)
    {
        await using var transazione = await db.Database.BeginTransactionAsync(ct);
        var utente = await db.Utenti.SingleAsync(u => u.Id == utenteCorrente.Id, ct);
        var abitazione = await creazione.CreaAsync(utente, richiesta.Nome.Trim(), Pulisci(richiesta.Indirizzo), ct);
        await transazione.CommitAsync(ct);

        var dto = new AbitazioneDto(abitazione.Id, abitazione.Nome, abitazione.Indirizzo, RuoloAbitazione.Amministratore, 1);
        return TypedResults.Created($"/api/v1/abitazioni/{abitazione.Id}", dto);
    }

    private static async Task<Ok<AbitazioneDto>> Dettaglio(
        CasaDbContext db, IAbitazioneCorrente corrente, CancellationToken ct) =>
        TypedResults.Ok(await CaricaDtoAsync(db, corrente, ct));

    private static async Task<Ok<AbitazioneDto>> Modifica(
        CasaDbContext db, IAbitazioneCorrente corrente, AbitazioneRichiesta richiesta, CancellationToken ct)
    {
        var abitazione = await db.Abitazioni.SingleAsync(a => a.Id == corrente.Id, ct);
        abitazione.Nome = richiesta.Nome.Trim();
        abitazione.Indirizzo = Pulisci(richiesta.Indirizzo);
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(await CaricaDtoAsync(db, corrente, ct));
    }

    private static async Task<NoContent> Elimina(
        GestioneMembri gestione, IAbitazioneCorrente corrente, CancellationToken ct)
    {
        await gestione.EliminaAbitazioneAsync(corrente.Id, ct);
        return TypedResults.NoContent();
    }

    private static Task<AbitazioneDto> CaricaDtoAsync(CasaDbContext db, IAbitazioneCorrente corrente, CancellationToken ct)
    {
        var ruolo = corrente.Ruolo;
        return db.Abitazioni.AsNoTracking()
            .Where(a => a.Id == corrente.Id)
            .Select(a => new AbitazioneDto(a.Id, a.Nome, a.Indirizzo, ruolo, a.Membri.Count))
            .SingleAsync(ct);
    }

    private static string? Pulisci(string? testo) => string.IsNullOrWhiteSpace(testo) ? null : testo.Trim();
}
