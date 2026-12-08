using Casa.Domain;
using Casa.Infrastructure.Ripartizione;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Casa.Infrastructure.Ricorrenze;

/// <summary>
/// Quanto registrato per una ricorrenza, con gli avvisi (anagrafiche disattivate).
/// <c>Creati</c> = movimenti semplici; <c>BolletteCreate</c> = bollette, anche se pagate in automatico.
/// </summary>
public sealed record EsitoRicorrenza(int Id, string Nome, int Creati, List<string> Avvisi, int BolletteCreate = 0)
{
    public int Occorrenze => Creati + BolletteCreate;
}

public sealed record EsitoGenerazione(int MovimentiCreati, int BolletteCreate, List<EsitoRicorrenza> Ricorrenze)
{
    public static readonly EsitoGenerazione Vuoto = new(0, 0, []);
}

/// <summary>
/// Registra le occorrenze dovute delle ricorrenze attive: ogni occorrenza con data uguale o anteriore
/// a <c>oggi</c> e non ancora registrata, come movimento oppure, per le ricorrenze collegate a un'utenza,
/// come bolletta. Idempotente anche con richieste concorrenti.
/// </summary>
public interface IGeneratoreRicorrenze
{
    /// <param name="ricorrenzaId">Limita la generazione a una ricorrenza (es. alla riattivazione).</param>
    Task<EsitoGenerazione> GeneraAsync(int abitazioneId, DateOnly oggi, int? ricorrenzaId, CancellationToken ct);
}

/// <summary>
/// Una transazione per ricorrenza: la riga è bloccata con <c>FOR UPDATE SKIP LOCKED</c>, così due
/// richieste contemporanee non lavorano la stessa ricorrenza (la seconda la salta). Gli indici UNIQUE
/// (MovimentoRicorrenteId, DataOccorrenza) di Movimento e Bolletta restano l'ultima garanzia contro i doppioni.
/// Usa il DbContext della richiesta: va chiamato senza modifiche in sospeso.
/// </summary>
public sealed class GeneratoreRicorrenze(CasaDbContext db, RipartizioneMovimenti ripartizione) : IGeneratoreRicorrenze
{
    /// <summary>Occorrenze (movimenti più bollette) generate al massimo per chiamata: le altre alla successiva.</summary>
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
            // Una ricorrenza bloccata (es. categoria di sistema mancante) non registra nulla ma va segnalata.
            if (await GeneraRicorrenzaAsync(abitazioneId, id, oggi, residuo, ct) is { } esito
                && (esito.Occorrenze > 0 || esito.Avvisi.Count > 0))
            {
                esiti.Add(esito);
                residuo -= esito.Occorrenze;
            }
        }

        return new EsitoGenerazione(esiti.Sum(e => e.Creati), esiti.Sum(e => e.BolletteCreate), esiti);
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

        // Ricorrenza collegata a un'utenza: l'utenza (anche disattivata) e la categoria di sistema delle bollette.
        Utenza? utenza = null;
        var categoriaUtenzeId = 0;
        if (ricorrenza.UtenzaId is { } utenzaId)
        {
            utenza = await db.Utenze.AsNoTracking().SingleAsync(u => u.Id == utenzaId && u.AbitazioneId == abitazioneId, ct);
            if (await CategoriaUtenzeAsync(abitazioneId, ct) is not { } categoriaId)
            {
                // Senza la categoria non si registra nulla e la ricorrenza non avanza.
                await transazione.RollbackAsync(ct);
                return new EsitoRicorrenza(ricorrenza.Id, ricorrenza.Nome, 0,
                    [$"Manca la categoria di sistema delle bollette: \"{ricorrenza.Nome}\" non è stata registrata."]);
            }
            categoriaUtenzeId = categoriaId;
        }

        // Occorrenze già presenti (stato incoerente, es. dati importati): si saltano invece di fallire.
        var giaRegistrate = (await db.Movimenti.AsNoTracking()
            .Where(m => m.MovimentoRicorrenteId == id && m.DataOccorrenza <= oggi)
            .Select(m => m.DataOccorrenza!.Value)
            .ToListAsync(ct)).ToHashSet();
        giaRegistrate.UnionWith(await db.Bollette.AsNoTracking()
            .Where(b => b.MovimentoRicorrenteId == id && b.DataOccorrenza <= oggi)
            .Select(b => b.DataOccorrenza!.Value)
            .ToListAsync(ct));

        var movimenti = 0;
        var bollette = 0;
        var nonRipartiti = 0;
        while (movimenti + bollette < massimo && ricorrenza.ProssimaData is { } data && data <= oggi)
        {
            if (giaRegistrate.Contains(data))
            {
                ricorrenza.Salta();
                continue;
            }

            var bolletta = utenza is null ? null : ricorrenza.GeneraBollettaProssima(utenza, categoriaUtenzeId);
            var movimento = bolletta is null ? ricorrenza.GeneraProssima() : bolletta.Movimento;

            // Ripartito come un'uscita inserita a mano senza pagatore indicato (proposta dalla modalità).
            if (movimento is not null && (await ripartizione.ApplicaAsync(movimento, DatiRipartizione.Proposta, ct)).Count > 0)
            {
                nonRipartiti++;
            }

            if (bolletta is not null)
            {
                // Il movimento del pagamento automatico, se c'è, è inserito con la bolletta.
                db.Bollette.Add(bolletta);
                bollette++;
            }
            else
            {
                db.Movimenti.Add(movimento!);
                movimenti++;
            }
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

        var avvisi = await AvvisiAsync(ricorrenza, utenza, ct);
        if (nonRipartiti > 0)
        {
            avvisi.Add($"\"{ricorrenza.Nome}\" non è stata divisa tra i membri: nessuno ha un peso maggiore di zero.");
        }
        return new EsitoRicorrenza(ricorrenza.Id, ricorrenza.Nome, movimenti, avvisi, bollette);
    }

    /// <summary>Categoria di sistema delle uscite delle bollette ("Utenze"), cercata per flag e tipo.</summary>
    private Task<int?> CategoriaUtenzeAsync(int abitazioneId, CancellationToken ct) =>
        db.Categorie.AsNoTracking()
            .Where(c => c.AbitazioneId == abitazioneId && c.DiSistema && c.Tipo == TipoMovimento.Uscita)
            .OrderBy(c => c.Id)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync(ct);

    /// <summary>La generazione non si blocca se le anagrafiche sono disattivate, ma lo segnala.</summary>
    private async Task<List<string>> AvvisiAsync(MovimentoRicorrente ricorrenza, Utenza? utenza, CancellationToken ct)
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

        if (ricorrenza.FornitoreId is { } fornitoreId
            && !await db.Fornitori.AnyAsync(f => f.Id == fornitoreId && f.Attiva, ct))
        {
            avvisi.Add($"Il fornitore di \"{ricorrenza.Nome}\" è disattivato: aggiorna la ricorrenza.");
        }

        if (utenza is { Attiva: false })
        {
            avvisi.Add($"L'utenza \"{utenza.Nome}\" di \"{ricorrenza.Nome}\" è disattivata: aggiorna la ricorrenza.");
        }
        return avvisi;
    }
}
