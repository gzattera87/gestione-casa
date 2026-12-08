using Casa.Domain;
using Microsoft.EntityFrameworkCore;

namespace Casa.Infrastructure.Ripartizione;

/// <summary>Peso di un membro attuale, con il nome da mostrare.</summary>
public sealed record PesoMembro(int UtenteId, string Nome, short Peso);

/// <summary>
/// Pesi predefiniti dei membri. Ogni membro attuale ha una riga <see cref="QuotaMembro"/> dalla prima
/// attivazione; un membro senza riga (es. entrato prima che la ripartizione fosse mai configurata)
/// vale <see cref="PesoPredefinito"/>.
/// </summary>
public static class PesiMembri
{
    public const short PesoPredefinito = 1;

    /// <summary>Membri attuali con il loro peso, in ordine di <c>UtenteId</c>.</summary>
    public static Task<List<PesoMembro>> CorrentiAsync(CasaDbContext db, int abitazioneId, CancellationToken ct) =>
        db.MembriAbitazione.AsNoTracking()
            .Where(m => m.AbitazioneId == abitazioneId)
            .OrderBy(m => m.UtenteId)
            .Select(m => new PesoMembro(
                m.UtenteId,
                m.Utente.NomeVisualizzato ?? m.Utente.Email,
                db.QuoteMembri.IgnoreQueryFilters()
                    .Where(q => q.AbitazioneId == abitazioneId && q.UtenteId == m.UtenteId)
                    .Select(q => (short?)q.Peso)
                    .FirstOrDefault() ?? PesoPredefinito))
            .ToListAsync(ct);

    /// <summary>
    /// Nuovo membro: riceve peso 1 se la ripartizione dell'abitazione è già stata configurata
    /// (altrimenti la riga nasce alla prima attivazione). SQL diretto: chi accetta un invito non ha
    /// ancora un'abitazione corrente.
    /// </summary>
    public static Task<int> AggiungiMembroAsync(CasaDbContext db, int abitazioneId, int utenteId, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "QuotaMembro" ("AbitazioneId", "UtenteId", "Peso", "CreatoIl", "ModificatoIl")
            SELECT {abitazioneId}, {utenteId}, {PesoPredefinito}, now(), now()
            WHERE EXISTS (SELECT 1 FROM "QuotaMembro" WHERE "AbitazioneId" = {abitazioneId})
            ON CONFLICT ("AbitazioneId", "UtenteId") DO NOTHING
            """, ct);

    /// <summary>Membro uscito: perde il peso; le quote già fissate nei movimenti restano.</summary>
    public static Task<int> RimuoviMembroAsync(CasaDbContext db, int abitazioneId, int utenteId, CancellationToken ct) =>
        db.QuoteMembri.IgnoreQueryFilters()
            .Where(q => q.AbitazioneId == abitazioneId && q.UtenteId == utenteId)
            .ExecuteDeleteAsync(ct);
}
