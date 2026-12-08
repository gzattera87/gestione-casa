using Casa.Domain;
using Casa.Infrastructure.Ripartizione;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Casa.Infrastructure.Ricorrenze;

/// <summary>Movimenti registrati per una ricorrenza, con gli avvisi (anagrafiche disattivate).</summary>
public sealed record EsitoRicorrenza(int Id, string Nome, int Creati, List<string> Avvisi);

public sealed record EsitoGenerazione(int MovimentiCreati, List<EsitoRicorrenza> Ricorrenze)
{
    public static readonly EsitoGenerazione Vuoto = new(0, []);
}

/// <summary>
/// Registra i movimenti dovuti delle ricorrenze attive: ogni occorrenza con data uguale o anteriore
/// a <c>oggi</c> e non ancora registrata. Idempotente anche con richieste concorrenti.
/// </summary>
public interface IGeneratoreRicorrenze
{
    /// <param name="ricorrenzaId">Limita la generazione a una ricorrenza (es. alla riattivazione).</param>
    Task<EsitoGenerazione> GeneraAsync(int abitazioneId, DateOnly oggi, int? ricorrenzaId, CancellationToken ct);
}

/// <summary>
/// Una transazione per ricorrenza: la riga è bloccata con <c>FOR UPDATE SKIP LOCKED</c>, così due
/// richieste contemporanee non lavorano la stessa ricorrenza (la seconda la salta). L'indice UNIQUE
/// (MovimentoRicorrenteId, DataOccorrenza) resta l'ultima garanzia contro i doppioni.
/// Usa il DbContext della richiesta: va chiamato senza modifiche in sospeso.
/// </summary>
public sealed class GeneratoreRicorrenze(CasaDbContext db, RipartizioneMovimenti ripartizione) : IGeneratoreRicorrenze
{
    /// <summary>Occorrenze generate al massimo per chiamata: le altre alla chiamata successiva.</summary>
    public const int MassimoPerChiamata = 400;

    public async Task<EsitoGenerazione> GeneraAsync(int abitazioneId, DateOnly oggi, int? ricorrenzaId, CancellationToken ct)
    {
        var dovute = await db.MovimentiRicorrenti.AsNoTracking()
            .Where(r => r.AbitazioneId == abitazioneId && r.Attiva && r.ProssimaData <= oggi)
            .Where(r => ricorrenzaId == null || r.Id == ricorrenzaId)
            .OrderBy(r => r.ProssimaData)
            .ThenBy(r => r.Id)
            .Select(r => r.Id)
            .ToListAsync(ct);

        var esiti = new List<EsitoRicorrenza>();
        var residuo = MassimoPerChiamata;
        foreach (var id in dovute)
        {
            if (residuo == 0)
            {
                break;
            }
            if (await GeneraRicorrenzaAsync(abitazioneId, id, oggi, residuo, ct) is { Creati: > 0 } esito)
            {
                esiti.Add(esito);
                residuo -= esito.Creati;
            }
        }

        return new EsitoGenerazione(esiti.Sum(e => e.Creati), esiti);
    }

    private async Task<EsitoRicorrenza?> GeneraRicorrenzaAsync(
        int abitazioneId, int id, DateOnly oggi, int massimo, CancellationToken ct)
    {
        await using var transazione = await db.Database.BeginTransactionAsync(ct);

        // Riletta sotto lock: se un'altra richiesta la sta generando la si salta, se l'ha appena
        // generata la condizione su ProssimaData non è più vera.
        var ricorrenza = await db.MovimentiRicorrenti
            .FromSql($"""
                SELECT * FROM "MovimentoRicorrente"
                WHERE "Id" = {id} AND "AbitazioneId" = {abitazioneId} AND "Attiva" AND "ProssimaData" <= {oggi}
                FOR UPDATE SKIP LOCKED
                """)
            .SingleOrDefaultAsync(ct);
        if (ricorrenza is null)
        {
            return null;
        }

        // Occorrenze già presenti (stato incoerente, es. dati importati): si saltano invece di fallire.
        var giaRegistrate = (await db.Movimenti.AsNoTracking()
            .Where(m => m.MovimentoRicorrenteId == id && m.DataOccorrenza <= oggi)
            .Select(m => m.DataOccorrenza!.Value)
            .ToListAsync(ct)).ToHashSet();

        var creati = 0;
        var nonRipartiti = 0;
        while (creati < massimo && ricorrenza.ProssimaData is { } data && data <= oggi)
        {
            if (giaRegistrate.Contains(data))
            {
                ricorrenza.Salta();
                continue;
            }
            var movimento = ricorrenza.GeneraProssima();
            // Ripartita come un'uscita inserita a mano senza pagatore indicato (proposta dalla modalità).
            if ((await ripartizione.ApplicaAsync(movimento, DatiRipartizione.Proposta, ct)).Count > 0)
            {
                nonRipartiti++;
            }
            db.Movimenti.Add(movimento);
            creati++;
        }

        try
        {
            await db.SaveChangesAsync(ct);
            await transazione.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Già generata da un'altra richiesta: nulla da registrare qui.
            await transazione.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return null;
        }

        var avvisi = await AvvisiAsync(ricorrenza, ct);
        if (nonRipartiti > 0)
        {
            avvisi.Add($"\"{ricorrenza.Nome}\" non è stata divisa tra i membri: nessuno ha un peso maggiore di zero.");
        }
        return new EsitoRicorrenza(ricorrenza.Id, ricorrenza.Nome, creati, avvisi);
    }

    /// <summary>La generazione non si blocca se le anagrafiche sono disattivate, ma lo segnala.</summary>
    private async Task<List<string>> AvvisiAsync(MovimentoRicorrente ricorrenza, CancellationToken ct)
    {
        var avvisi = new List<string>();
        if (ricorrenza.CategoriaId is { } categoriaId
            && !await db.Categorie.AnyAsync(c => c.Id == categoriaId && c.Attiva, ct))
        {
            avvisi.Add($"La categoria di \"{ricorrenza.Nome}\" è disattivata: aggiorna la ricorrenza.");
        }

        int?[] modalita = [ricorrenza.ModalitaPagamentoId, ricorrenza.ModalitaDestinazioneId];
        var disattivate = await db.ModalitaPagamento
            .Where(m => modalita.Contains(m.Id) && !m.Attiva)
            .AnyAsync(ct);
        if (disattivate)
        {
            avvisi.Add($"La modalità di pagamento di \"{ricorrenza.Nome}\" è disattivata: aggiorna la ricorrenza.");
        }
        return avvisi;
    }
}
