using Casa.Domain;
using Casa.Domain.Contesto;
using Casa.Infrastructure;
using Casa.Infrastructure.Contesto;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Abitazioni;

/// <summary>
/// Verifica che l'utente corrente sia membro dell'abitazione {abitazioneId} della rotta
/// e la imposta come abitazione corrente. Non membro o abitazione inesistente → 404.
/// </summary>
public sealed class MembroAbitazioneFilter(
    CasaDbContext db,
    IUtenteCorrente utenteCorrente,
    AbitazioneCorrente abitazioneCorrente,
    CacheAppartenenza cacheAppartenenza) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;

        if (!utenteCorrente.Impostato
            || !int.TryParse(http.GetRouteValue("abitazioneId")?.ToString(), out var abitazioneId))
        {
            return NonTrovata();
        }

        var utenteId = utenteCorrente.Id;
        var ruolo = await cacheAppartenenza.OttieniRuoloAsync(
            utenteId,
            abitazioneId,
            ct => db.MembriAbitazione
                .Where(m => m.UtenteId == utenteId && m.AbitazioneId == abitazioneId)
                .Select(m => (RuoloAbitazione?)m.Ruolo)
                .SingleOrDefaultAsync(ct),
            http.RequestAborted);

        if (ruolo is null)
        {
            return NonTrovata();
        }

        abitazioneCorrente.Imposta(abitazioneId, ruolo.Value);
        return await next(context);
    }

    private static IResult NonTrovata() =>
        TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "Abitazione non trovata");
}
