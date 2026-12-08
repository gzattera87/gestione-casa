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
}

/// <summary>
/// Verifica l'uso nei dati dell'abitazione corrente: movimenti e movimenti ricorrenti (origine o
/// destinazione per le modalità) e, per le modalità, utenze o categorie che la indicano come abituale.
/// </summary>
public sealed class UsoAnagraficheMovimenti(CasaDbContext db) : IUsoAnagrafiche
{
    public async Task<bool> CategoriaUsataAsync(int categoriaId, CancellationToken cancellationToken) =>
        await db.Movimenti.AnyAsync(m => m.CategoriaId == categoriaId, cancellationToken)
        || await db.MovimentiRicorrenti.AnyAsync(r => r.CategoriaId == categoriaId, cancellationToken);

    public async Task<bool> ModalitaPagamentoUsataAsync(int modalitaPagamentoId, CancellationToken cancellationToken) =>
        await db.Movimenti.AnyAsync(
            m => m.ModalitaPagamentoId == modalitaPagamentoId || m.ModalitaDestinazioneId == modalitaPagamentoId,
            cancellationToken)
        || await db.MovimentiRicorrenti.AnyAsync(
            r => r.ModalitaPagamentoId == modalitaPagamentoId || r.ModalitaDestinazioneId == modalitaPagamentoId,
            cancellationToken)
        || await db.Utenze.AnyAsync(u => u.ModalitaPagamentoId == modalitaPagamentoId, cancellationToken)
        || await db.Categorie.AnyAsync(c => c.ModalitaPagamentoId == modalitaPagamentoId, cancellationToken);
}
