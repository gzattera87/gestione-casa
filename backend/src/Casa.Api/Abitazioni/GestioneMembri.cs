using Casa.Domain;
using Casa.Infrastructure;
using Casa.Infrastructure.Ripartizione;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Abitazioni;

public enum EsitoMembri
{
    Ok,
    MembroNonTrovato,
    /// <summary>L'operazione lascerebbe l'abitazione con membri ma senza Amministratori.</summary>
    UltimoAmministratore,
    /// <summary>È uscito l'unico membro: l'abitazione è stata eliminata con tutti i suoi dati.</summary>
    AbitazioneEliminata,
}

/// <summary>
/// Modifiche ai membri di un'abitazione con la regola "almeno un Amministratore".
/// Ogni operazione blocca le righe dei membri (<c>SELECT ... FOR UPDATE</c>) in una
/// transazione: due Amministratori che escono insieme vengono serializzati e il secondo
/// riceve <see cref="EsitoMembri.UltimoAmministratore"/>. Al termine invalida la cache
/// di appartenenza degli utenti coinvolti.
/// </summary>
public sealed class GestioneMembri(CasaDbContext db, CacheAppartenenza cacheAppartenenza)
{
    public async Task<EsitoMembri> CambiaRuoloAsync(
        int abitazioneId, int membroId, RuoloAbitazione ruolo, CancellationToken ct)
    {
        await using var transazione = await db.Database.BeginTransactionAsync(ct);
        var membri = await BloccaMembriAsync(abitazioneId, ct);

        var membro = membri.SingleOrDefault(m => m.Id == membroId);
        if (membro is null)
        {
            return EsitoMembri.MembroNonTrovato;
        }

        if (membro.Ruolo == RuoloAbitazione.Amministratore
            && ruolo != RuoloAbitazione.Amministratore
            && UnicoAmministratore(membri))
        {
            return EsitoMembri.UltimoAmministratore;
        }

        membro.Ruolo = ruolo;
        await db.SaveChangesAsync(ct);
        await transazione.CommitAsync(ct);

        cacheAppartenenza.Invalida(membro.UtenteId, abitazioneId);
        return EsitoMembri.Ok;
    }

    /// <summary>Rimozione da parte di un Amministratore (anche di sé stesso: equivale a uscire).</summary>
    public Task<EsitoMembri> RimuoviAsync(int abitazioneId, int membroId, CancellationToken ct) =>
        RimuoviAsync(abitazioneId, membri => membri.SingleOrDefault(m => m.Id == membroId), ct);

    /// <summary>Uscita volontaria; se è l'unico membro l'abitazione viene eliminata.</summary>
    public Task<EsitoMembri> EsciAsync(int abitazioneId, int utenteId, CancellationToken ct) =>
        RimuoviAsync(abitazioneId, membri => membri.SingleOrDefault(m => m.UtenteId == utenteId), ct);

    /// <summary>Elimina l'abitazione: la cascata del database cancella membri, inviti e tutti i dati.</summary>
    public async Task EliminaAbitazioneAsync(int abitazioneId, CancellationToken ct)
    {
        await using var transazione = await db.Database.BeginTransactionAsync(ct);
        var membri = await BloccaMembriAsync(abitazioneId, ct);
        await EliminaAsync(abitazioneId, membri, ct);
        await transazione.CommitAsync(ct);
        InvalidaCache(abitazioneId, membri);
    }

    private async Task<EsitoMembri> RimuoviAsync(
        int abitazioneId,
        Func<List<MembroAbitazione>, MembroAbitazione?> scegli,
        CancellationToken ct)
    {
        await using var transazione = await db.Database.BeginTransactionAsync(ct);
        var membri = await BloccaMembriAsync(abitazioneId, ct);

        var membro = scegli(membri);
        if (membro is null)
        {
            return EsitoMembri.MembroNonTrovato;
        }

        if (membri.Count == 1)
        {
            await EliminaAsync(abitazioneId, membri, ct);
            await transazione.CommitAsync(ct);
            InvalidaCache(abitazioneId, membri);
            return EsitoMembri.AbitazioneEliminata;
        }

        if (membro.Ruolo == RuoloAbitazione.Amministratore && UnicoAmministratore(membri))
        {
            return EsitoMembri.UltimoAmministratore;
        }

        // Movimenti e bollette registrati dal membro restano: CreatoDaUtenteId punta all'Utente.
        // Il peso nella ripartizione si toglie; quote e regolamenti già registrati restano (ex membro).
        db.MembriAbitazione.Remove(membro);
        await db.SaveChangesAsync(ct);
        await PesiMembri.RimuoviMembroAsync(db, abitazioneId, membro.UtenteId, ct);
        await transazione.CommitAsync(ct);

        cacheAppartenenza.Invalida(membro.UtenteId, abitazioneId);
        return EsitoMembri.Ok;
    }

    private Task<List<MembroAbitazione>> BloccaMembriAsync(int abitazioneId, CancellationToken ct) =>
        db.MembriAbitazione
            .FromSql($"""
                SELECT * FROM "MembroAbitazione"
                WHERE "AbitazioneId" = {abitazioneId}
                ORDER BY "Id"
                FOR UPDATE
                """)
            .ToListAsync(ct);

    private async Task EliminaAsync(int abitazioneId, List<MembroAbitazione> membri, CancellationToken ct)
    {
        foreach (var membro in membri)
        {
            db.Entry(membro).State = EntityState.Detached;
        }
        await db.Abitazioni.Where(a => a.Id == abitazioneId).ExecuteDeleteAsync(ct);
    }

    private void InvalidaCache(int abitazioneId, List<MembroAbitazione> membri)
    {
        foreach (var membro in membri)
        {
            cacheAppartenenza.Invalida(membro.UtenteId, abitazioneId);
        }
    }

    private static bool UnicoAmministratore(List<MembroAbitazione> membri) =>
        membri.Count(m => m.Ruolo == RuoloAbitazione.Amministratore) == 1;
}
