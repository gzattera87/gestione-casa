using Casa.Api.Comune;
using Casa.Domain;
using Casa.Infrastructure;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Anagrafiche;

/// <summary>Controlli sul fornitore indicato da categorie, movimenti, ricorrenze e utenze.</summary>
public static class VerificheFornitore
{
    public const string Campo = "fornitoreId";

    /// <summary>
    /// Il fornitore deve esistere nell'abitazione corrente (il filtro globale esclude le altre) ed essere
    /// attivo, salvo che sia quello già indicato; un giroconto non ne ha. Null se va bene o se non è indicato.
    /// </summary>
    public static async Task<string?> ErroreFornitoreAsync(
        this CasaDbContext db, int? fornitoreId, int? giaAssociato, CancellationToken ct, TipoMovimento? tipo = null)
    {
        if (fornitoreId is null)
        {
            return null;
        }
        if (tipo == TipoMovimento.Giroconto)
        {
            return "Un giroconto non ha fornitore.";
        }

        var attivo = await db.Fornitori.AsNoTracking()
            .Where(f => f.Id == fornitoreId)
            .Select(f => (bool?)f.Attiva)
            .SingleOrDefaultAsync(ct);
        if (attivo is null)
        {
            return "Il fornitore non esiste in questa abitazione.";
        }
        if (attivo == false && fornitoreId != giaAssociato)
        {
            return "Il fornitore è disattivato.";
        }
        return null;
    }

    /// <summary>Come <see cref="ErroreFornitoreAsync"/>, come risposta 400 sul campo <c>fornitoreId</c>.</summary>
    public static async Task<ValidationProblem?> VerificaFornitoreAsync(
        this CasaDbContext db, int? fornitoreId, int? giaAssociato, CancellationToken ct) =>
        await db.ErroreFornitoreAsync(fornitoreId, giaAssociato, ct) is { } errore
            ? Problemi.NonValido(Campo, errore)
            : null;
}
