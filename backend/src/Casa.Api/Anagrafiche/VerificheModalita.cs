using Casa.Api.Comune;
using Casa.Infrastructure;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Anagrafiche;

/// <summary>Controlli sulla modalità di pagamento abituale di utenze e categorie e sul conto di una modalità.</summary>
public static class VerificheModalita
{
    /// <summary>
    /// La modalità abituale deve esistere nell'abitazione corrente (il filtro globale esclude le altre)
    /// ed essere attiva, salvo che sia quella già associata. Null se va bene o se non è indicata.
    /// </summary>
    public static async Task<ValidationProblem?> VerificaModalitaAbitualeAsync(
        this CasaDbContext db, int? modalitaId, int? giaAssociata, CancellationToken ct)
    {
        if (modalitaId is null)
        {
            return null;
        }

        var attiva = await db.ModalitaPagamento.AsNoTracking()
            .Where(m => m.Id == modalitaId)
            .Select(m => (bool?)m.Attiva)
            .SingleOrDefaultAsync(ct);
        if (attiva is null)
        {
            return Problemi.NonValido("modalitaPagamentoId", "La modalità di pagamento non esiste in questa abitazione.");
        }
        if (attiva == false && modalitaId != giaAssociata)
        {
            return Problemi.NonValido("modalitaPagamentoId", "La modalità di pagamento è disattivata.");
        }
        return null;
    }

    /// <summary>
    /// Il conto collegato a una modalità deve esistere nell'abitazione corrente (il filtro globale esclude
    /// le altre) ed essere attivo, salvo che sia quello già collegato. Null se va bene o se non è indicato.
    /// </summary>
    public static async Task<ValidationProblem?> VerificaContoAsync(
        this CasaDbContext db, int? contoId, int? giaAssociato, CancellationToken ct)
    {
        if (contoId is null)
        {
            return null;
        }

        var attivo = await db.Conti.AsNoTracking()
            .Where(c => c.Id == contoId)
            .Select(c => (bool?)c.Attivo)
            .SingleOrDefaultAsync(ct);
        if (attivo is null)
        {
            return Problemi.NonValido("contoId", "Il conto non esiste in questa abitazione.");
        }
        if (attivo == false && contoId != giaAssociato)
        {
            return Problemi.NonValido("contoId", "Il conto è disattivato.");
        }
        return null;
    }
}
