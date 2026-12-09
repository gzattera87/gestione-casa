using Casa.Api.Abitazioni;
using Casa.Api.Comune;
using Casa.Domain;
using Casa.Domain.Contesto;
using Casa.Infrastructure;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Notifiche;

public sealed record PreferenzeNotificheDto(bool PromemoriaBollette, int GiorniPreavviso);

public sealed class PreferenzeNotificheValidator : AbstractValidator<PreferenzeNotificheDto>
{
    public PreferenzeNotificheValidator() =>
        RuleFor(r => r.GiorniPreavviso)
            .Must(g => MembroAbitazione.GiorniPreavvisoAmmessi.Contains((short)g))
            .WithMessage($"Il preavviso può essere di {string.Join(", ", MembroAbitazione.GiorniPreavvisoAmmessi)} giorni.");
}

/// <summary>
/// /api/v1/abitazioni/{abitazioneId}/notifiche/preferenze: preferenze del membro corrente in
/// questa abitazione. Ognuno legge e modifica solo le proprie.
/// </summary>
public sealed class PreferenzeNotificheEndpoints : IModuloAbitazione
{
    public void Map(RouteGroupBuilder abitazione)
    {
        var preferenze = abitazione.MapGroup("/notifiche/preferenze").WithTags("Notifiche");

        preferenze.MapGet("/", Leggi).WithName("GetPreferenzeNotifiche");
        preferenze.MapPut("/", Modifica).Valida<PreferenzeNotificheDto>();
    }

    private static async Task<Ok<PreferenzeNotificheDto>> Leggi(
        CasaDbContext db, IAbitazioneCorrente abitazione, IUtenteCorrente utente, CancellationToken ct)
    {
        var membro = await MembroAsync(db, abitazione, utente, ct);
        return TypedResults.Ok(new PreferenzeNotificheDto(membro.PromemoriaBollette, membro.GiorniPreavvisoBollette));
    }

    private static async Task<Ok<PreferenzeNotificheDto>> Modifica(
        CasaDbContext db, IAbitazioneCorrente abitazione, IUtenteCorrente utente, PreferenzeNotificheDto richiesta, CancellationToken ct)
    {
        var membro = await MembroAsync(db, abitazione, utente, ct);
        membro.PromemoriaBollette = richiesta.PromemoriaBollette;
        membro.GiorniPreavvisoBollette = (short)richiesta.GiorniPreavviso;
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(new PreferenzeNotificheDto(membro.PromemoriaBollette, membro.GiorniPreavvisoBollette));
    }

    /// <summary>Il filtro del gruppo ha già verificato che l'utente sia membro dell'abitazione.</summary>
    private static Task<MembroAbitazione> MembroAsync(
        CasaDbContext db, IAbitazioneCorrente abitazione, IUtenteCorrente utente, CancellationToken ct)
    {
        var abitazioneId = abitazione.Id;
        var utenteId = utente.Id;
        return db.MembriAbitazione.SingleAsync(m => m.AbitazioneId == abitazioneId && m.UtenteId == utenteId, ct);
    }
}
