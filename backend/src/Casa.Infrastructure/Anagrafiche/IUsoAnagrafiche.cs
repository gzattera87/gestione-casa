using Microsoft.EntityFrameworkCore;

namespace Casa.Infrastructure.Anagrafiche;

/// <summary>
/// Dice se un'anagrafica è usata da dati che la referenziano (movimenti, bollette).
/// Un'anagrafica usata non si cancella ma si disattiva, e una categoria usata non cambia tipo.
/// </summary>
public interface IUsoAnagrafiche
{
    Task<bool> CategoriaUsataAsync(int categoriaId, CancellationToken cancellationToken);

    Task<bool> ModalitaPagamentoUsataAsync(int modalitaPagamentoId, CancellationToken cancellationToken);
}

/// <summary>Verifica l'uso nei movimenti dell'abitazione corrente (origine o destinazione per le modalità).</summary>
public sealed class UsoAnagraficheMovimenti(CasaDbContext db) : IUsoAnagrafiche
{
    public Task<bool> CategoriaUsataAsync(int categoriaId, CancellationToken cancellationToken) =>
        db.Movimenti.AnyAsync(m => m.CategoriaId == categoriaId, cancellationToken);

    public Task<bool> ModalitaPagamentoUsataAsync(int modalitaPagamentoId, CancellationToken cancellationToken) =>
        db.Movimenti.AnyAsync(
            m => m.ModalitaPagamentoId == modalitaPagamentoId || m.ModalitaDestinazioneId == modalitaPagamentoId,
            cancellationToken);
}
