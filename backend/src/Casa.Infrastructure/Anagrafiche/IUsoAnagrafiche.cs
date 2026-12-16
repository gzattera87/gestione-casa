using Microsoft.EntityFrameworkCore;

namespace Casa.Infrastructure.Anagrafiche;

/// <summary>
/// Dice se un'anagrafica è usata da dati che la referenziano (movimenti, utenze, bollette).
/// Un'anagrafica usata non si cancella ma si disattiva, e una categoria usata non cambia tipo.
/// </summary>
public interface IUsoAnagrafiche
{
    Task<bool> CategoriaUsataAsync(int categoriaId, CancellationToken cancellationToken);

    Task<bool> ModalitaPagamentoUsataAsync(int modalitaPagamentoId, CancellationToken cancellationToken);

    Task<bool> FornitoreUsatoAsync(int fornitoreId, CancellationToken cancellationToken);

    Task<bool> UtenzaUsataAsync(int utenzaId, CancellationToken cancellationToken);

    Task<bool> ContoUsatoAsync(int contoId, CancellationToken cancellationToken);

    Task<bool> CategoriaUtenzaUsataAsync(int categoriaUtenzaId, CancellationToken cancellationToken);
}

/// <summary>
/// Verifica l'uso nei dati dell'abitazione corrente: movimenti e movimenti ricorrenti (origine o
/// destinazione per le modalità) e, per le modalità, utenze o categorie che la indicano come abituale.
/// </summary>
public sealed class UsoAnagraficheMovimenti(CasaDbContext db) : IUsoAnagrafiche
{
    public async Task<bool> CategoriaUsataAsync(int categoriaId, CancellationToken cancellationToken) =>
        await db.Movimenti.AnyAsync(m => m.CategoriaId == categoriaId, cancellationToken)
        || await db.MovimentiRicorrenti.AnyAsync(r => r.CategoriaId == categoriaId, cancellationToken)
        || await db.Abitazioni.AnyAsync(
            a => a.CategoriaDebitiId == categoriaId || a.CategoriaCreditiId == categoriaId, cancellationToken);

    public async Task<bool> ModalitaPagamentoUsataAsync(int modalitaPagamentoId, CancellationToken cancellationToken) =>
        await db.Movimenti.AnyAsync(
            m => m.ModalitaPagamentoId == modalitaPagamentoId || m.ModalitaDestinazioneId == modalitaPagamentoId,
            cancellationToken)
        || await db.MovimentiRicorrenti.AnyAsync(
            r => r.ModalitaPagamentoId == modalitaPagamentoId || r.ModalitaDestinazioneId == modalitaPagamentoId,
            cancellationToken)
        || await db.Utenze.AnyAsync(u => u.ModalitaPagamentoId == modalitaPagamentoId, cancellationToken)
        || await db.Categorie.AnyAsync(c => c.ModalitaPagamentoId == modalitaPagamentoId, cancellationToken);

    /// <summary>Indicato da movimenti, movimenti ricorrenti, categorie (abituale) o utenze.</summary>
    public async Task<bool> FornitoreUsatoAsync(int fornitoreId, CancellationToken cancellationToken) =>
        await db.Movimenti.AnyAsync(m => m.FornitoreId == fornitoreId, cancellationToken)
        || await db.MovimentiRicorrenti.AnyAsync(r => r.FornitoreId == fornitoreId, cancellationToken)
        || await db.Categorie.AnyAsync(c => c.FornitoreId == fornitoreId, cancellationToken)
        || await db.Utenze.AnyAsync(u => u.FornitoreId == fornitoreId, cancellationToken);

    /// <summary>Con bollette registrate o collegata a movimenti ricorrenti.</summary>
    public async Task<bool> UtenzaUsataAsync(int utenzaId, CancellationToken cancellationToken) =>
        await db.Bollette.AnyAsync(b => b.UtenzaId == utenzaId, cancellationToken)
        || await db.MovimentiRicorrenti.AnyAsync(r => r.UtenzaId == utenzaId, cancellationToken);

    /// <summary>Assegnata ad almeno un'utenza, attiva o no.</summary>
    public Task<bool> CategoriaUtenzaUsataAsync(int categoriaUtenzaId, CancellationToken cancellationToken) =>
        db.Utenze.AnyAsync(u => u.CategoriaUtenzaId == categoriaUtenzaId, cancellationToken);

    /// <summary>Con almeno una modalità collegata, attiva o no.</summary>
    public Task<bool> ContoUsatoAsync(int contoId, CancellationToken cancellationToken) =>
        db.ModalitaPagamento.AnyAsync(m => m.ContoId == contoId, cancellationToken);
}
