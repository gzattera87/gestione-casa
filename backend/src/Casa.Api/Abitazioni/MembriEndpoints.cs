using Casa.Api.Comune;
using Casa.Domain;
using Casa.Domain.Contesto;
using Casa.Infrastructure;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Abitazioni;

/// <summary>Membro dell'abitazione; <c>Id</c> è l'Id del MembroAbitazione, da usare nelle rotte /membri/{membroId}.</summary>
public sealed record MembroDto(int Id, int UtenteId, string? Nome, string Email, RuoloAbitazione Ruolo, bool SonoIo);

public sealed record RuoloRichiesta(RuoloAbitazione Ruolo);

public sealed class RuoloRichiestaValidator : AbstractValidator<RuoloRichiesta>
{
    public RuoloRichiestaValidator() => RuleFor(r => r.Ruolo).IsInEnum();
}

/// <summary>/api/v1/abitazioni/{abitazioneId}/membri: elenco, cambio ruolo, rimozione, abbandono.</summary>
public sealed class MembriEndpoints : IModuloAbitazione
{
    public void Map(RouteGroupBuilder abitazione)
    {
        var membri = abitazione.MapGroup("/membri").WithTags("Membri");

        membri.MapGet("/", Elenco).WithName("GetMembri");
        membri.MapPut("/{membroId:int}", CambiaRuolo).RichiedeAmministratore().Valida<RuoloRichiesta>();
        membri.MapDelete("/{membroId:int}", Rimuovi).RichiedeAmministratore();
        membri.MapDelete("/me", Abbandona);
    }

    private static async Task<Ok<List<MembroDto>>> Elenco(
        CasaDbContext db, IAbitazioneCorrente corrente, IUtenteCorrente utenteCorrente, CancellationToken ct)
    {
        var abitazioneId = corrente.Id;
        var utenteId = utenteCorrente.Id;
        var elenco = await db.MembriAbitazione.AsNoTracking()
            .Where(m => m.AbitazioneId == abitazioneId)
            .OrderBy(m => m.Ruolo)
            .ThenBy(m => m.Utente.NomeVisualizzato ?? m.Utente.Email)
            .Select(m => new MembroDto(
                m.Id, m.UtenteId, m.Utente.NomeVisualizzato, m.Utente.Email, m.Ruolo, m.UtenteId == utenteId))
            .ToListAsync(ct);
        return TypedResults.Ok(elenco);
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> CambiaRuolo(
        GestioneMembri gestione, IAbitazioneCorrente corrente, int membroId, RuoloRichiesta richiesta, CancellationToken ct) =>
        Risposta(await gestione.CambiaRuoloAsync(corrente.Id, membroId, richiesta.Ruolo, ct));

    private static async Task<Results<NoContent, ProblemHttpResult>> Rimuovi(
        GestioneMembri gestione, IAbitazioneCorrente corrente, int membroId, CancellationToken ct) =>
        Risposta(await gestione.RimuoviAsync(corrente.Id, membroId, ct));

    private static async Task<Results<NoContent, ProblemHttpResult>> Abbandona(
        GestioneMembri gestione, IAbitazioneCorrente corrente, IUtenteCorrente utenteCorrente, CancellationToken ct) =>
        Risposta(await gestione.EsciAsync(corrente.Id, utenteCorrente.Id, ct));

    private static Results<NoContent, ProblemHttpResult> Risposta(EsitoMembri esito) => esito switch
    {
        EsitoMembri.MembroNonTrovato => Problemi.NonTrovato("Membro non trovato"),
        EsitoMembri.UltimoAmministratore => Problemi.Conflitto(
            "L'abitazione deve avere almeno un Amministratore: nomina prima un altro Amministratore."),
        _ => TypedResults.NoContent(),
    };
}
