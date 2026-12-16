using Casa.Api.Abitazioni;
using Casa.Api.Comune;
using Casa.Domain;
using Casa.Infrastructure;
using Casa.Infrastructure.Anagrafiche;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Anagrafiche;

public sealed record CategoriaUtenzaDto(int Id, string Nome, bool Attiva);

/// <summary>Body di creazione e modifica. <c>Attiva</c> si usa solo in modifica (riattivazione con <c>true</c>).</summary>
public sealed record CategoriaUtenzaRichiesta(string Nome, bool? Attiva = null);

public sealed class CategoriaUtenzaRichiestaValidator : AbstractValidator<CategoriaUtenzaRichiesta>
{
    public CategoriaUtenzaRichiestaValidator()
    {
        RuleFor(r => r.Nome)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Il nome è obbligatorio.")
            .Must(n => n is null || n.Trim().Length <= CategoriaUtenza.LunghezzaNome)
            .WithMessage($"Il nome ha al massimo {CategoriaUtenza.LunghezzaNome} caratteri.");
    }
}

public sealed class CategorieUtenzaEndpoints : IModuloAbitazione
{
    public void Map(RouteGroupBuilder abitazione)
    {
        var categorie = abitazione.MapGroup("/categorie-utenza").WithTags("Categorie utenze");

        categorie.MapGet("/", Elenco).WithName("GetCategorieUtenza");
        categorie.MapGet("/{id:int}", Dettaglio).WithName("GetCategoriaUtenza");
        categorie.MapPost("/", Crea).Valida<CategoriaUtenzaRichiesta>();
        categorie.MapPut("/{id:int}", Modifica).Valida<CategoriaUtenzaRichiesta>();
        categorie.MapDelete("/{id:int}", Elimina);
    }

    private static async Task<Ok<List<CategoriaUtenzaDto>>> Elenco(CasaDbContext db, bool? includiInattive, CancellationToken ct)
    {
        var query = db.CategorieUtenza.AsNoTracking();
        if (includiInattive != true)
        {
            query = query.Where(c => c.Attiva);
        }

        var elenco = await query.OrderBy(c => c.Nome.ToLower()).ThenBy(c => c.Id).Select(Proiezione).ToListAsync(ct);
        return TypedResults.Ok(elenco);
    }

    private static async Task<Results<Ok<CategoriaUtenzaDto>, ProblemHttpResult>> Dettaglio(
        CasaDbContext db, int id, CancellationToken ct)
    {
        var dto = await CaricaDtoAsync(db, id, ct);
        return dto is null ? NonTrovata() : TypedResults.Ok(dto);
    }

    private static async Task<Results<Created<CategoriaUtenzaDto>, ProblemHttpResult>> Crea(
        CasaDbContext db, int abitazioneId, CategoriaUtenzaRichiesta richiesta, CancellationToken ct)
    {
        var nome = richiesta.Nome.Trim();
        if (await NomeEsistenteAsync(db, nome, escludiId: null, ct))
        {
            return NomeDuplicato(nome);
        }

        var categoria = new CategoriaUtenza { Nome = nome };
        db.CategorieUtenza.Add(categoria);
        if (!await SalvaAsync(db, ct))
        {
            return NomeDuplicato(nome);
        }

        var dto = (await CaricaDtoAsync(db, categoria.Id, ct))!;
        return TypedResults.Created($"/api/v1/abitazioni/{abitazioneId}/categorie-utenza/{categoria.Id}", dto);
    }

    private static async Task<Results<Ok<CategoriaUtenzaDto>, ProblemHttpResult>> Modifica(
        CasaDbContext db, int id, CategoriaUtenzaRichiesta richiesta, CancellationToken ct)
    {
        var categoria = await db.CategorieUtenza.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (categoria is null)
        {
            return NonTrovata();
        }

        var nome = richiesta.Nome.Trim();
        if (await NomeEsistenteAsync(db, nome, escludiId: id, ct))
        {
            return NomeDuplicato(nome);
        }

        categoria.Nome = nome;
        categoria.Attiva = richiesta.Attiva ?? categoria.Attiva;
        if (!await SalvaAsync(db, ct))
        {
            return NomeDuplicato(nome);
        }

        return TypedResults.Ok((await CaricaDtoAsync(db, id, ct))!);
    }

    /// <summary>Cancella la categoria se mai assegnata (204), altrimenti la disattiva e la restituisce (200).</summary>
    private static async Task<Results<NoContent, Ok<CategoriaUtenzaDto>, ProblemHttpResult>> Elimina(
        CasaDbContext db, IUsoAnagrafiche uso, int id, CancellationToken ct)
    {
        var categoria = await db.CategorieUtenza.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (categoria is null)
        {
            return NonTrovata();
        }

        if (await uso.CategoriaUtenzaUsataAsync(id, ct))
        {
            categoria.Attiva = false;
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok((await CaricaDtoAsync(db, id, ct))!);
        }

        db.CategorieUtenza.Remove(categoria);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static Task<bool> NomeEsistenteAsync(CasaDbContext db, string nome, int? escludiId, CancellationToken ct)
    {
        var nomeMinuscolo = nome.ToLower();
        return db.CategorieUtenza.AnyAsync(c => c.Nome.ToLower() == nomeMinuscolo && c.Id != escludiId, ct);
    }

    /// <summary>Salva; false se un'altra richiesta ha nel frattempo occupato lo stesso nome.</summary>
    private static async Task<bool> SalvaAsync(CasaDbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.IsViolazioneUnicita())
        {
            return false;
        }
    }

    private static Task<CategoriaUtenzaDto?> CaricaDtoAsync(CasaDbContext db, int id, CancellationToken ct) =>
        db.CategorieUtenza.AsNoTracking().Where(c => c.Id == id).Select(Proiezione).SingleOrDefaultAsync(ct);

    private static readonly System.Linq.Expressions.Expression<Func<CategoriaUtenza, CategoriaUtenzaDto>> Proiezione =
        c => new CategoriaUtenzaDto(c.Id, c.Nome, c.Attiva);

    private static ProblemHttpResult NonTrovata() => Problemi.NonTrovato("Categoria utenza non trovata");

    private static ProblemHttpResult NomeDuplicato(string nome) =>
        Problemi.Conflitto($"Esiste già una categoria utenza \"{nome}\".");
}
