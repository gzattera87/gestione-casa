using Casa.Domain;
using Casa.Domain.Contesto;
using Casa.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Profilo;

public sealed record AbitazioneUtenteDto(int Id, string Nome, RuoloAbitazione Ruolo);

public sealed record MeDto(int Id, string Email, string? NomeVisualizzato, List<AbitazioneUtenteDto> Abitazioni);

public static class MeEndpoints
{
    public static RouteGroupBuilder MapMe(this RouteGroupBuilder v1)
    {
        v1.MapGet("/me", async (CasaDbContext db, IUtenteCorrente utenteCorrente, CancellationToken ct) =>
        {
            var utenteId = utenteCorrente.Id;
            var me = await db.Utenti
                .Where(u => u.Id == utenteId)
                .Select(u => new MeDto(
                    u.Id,
                    u.Email,
                    u.NomeVisualizzato,
                    u.Membri
                        .OrderBy(m => m.Abitazione.Nome)
                        .ThenBy(m => m.AbitazioneId)
                        .Select(m => new AbitazioneUtenteDto(m.AbitazioneId, m.Abitazione.Nome, m.Ruolo))
                        .ToList()))
                .SingleAsync(ct);

            return TypedResults.Ok(me);
        })
        .WithName("GetMe");

        return v1;
    }
}
