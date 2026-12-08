using Casa.Api.Abitazioni;
using Casa.Api.Comune;
using Casa.Domain;
using Casa.Infrastructure;
using Casa.Infrastructure.Anagrafiche;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Anagrafiche;

public sealed record FornitoreDto(int Id, string Nome, string? Note, bool Attiva);

/// <summary>Body di creazione e modifica. <c>Attiva</c> si usa solo in modifica (riattivazione con <c>true</c>).</summary>
public sealed record FornitoreRichiesta(string Nome, string? Note = null, bool? Attiva = null);

public sealed class FornitoreRichiestaValidator : AbstractValidator<FornitoreRichiesta>
{
    public FornitoreRichiestaValidator()
    {
        RuleFor(r => r.Nome)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Il nome è obbligatorio.")
            .Must(n => n is null || n.Trim().Length <= Fornitore.LunghezzaNome)
            .WithMessage($"Il nome ha al massimo {Fornitore.LunghezzaNome} caratteri.");
        RuleFor(r => r.Note).MaximumLength(Fornitore.LunghezzaNote);
    }
}

public sealed class FornitoriEndpoints : IModuloAbitazione
{
    public void Map(RouteGroupBuilder abitazione)
    {
        var fornitori = abitazione.MapGroup("/fornitori").WithTags("Fornitori");

        fornitori.MapGet("/", Elenco).WithName("GetFornitori");
        fornitori.MapGet("/{id:int}", Dettaglio).WithName("GetFornitore");
        fornitori.MapPost("/", Crea).Valida<FornitoreRichiesta>();
        fornitori.MapPut("/{id:int}", Modifica).Valida<FornitoreRichiesta>();
        fornitori.MapDelete("/{id:int}", Elimina);
    }

    private static async Task<Ok<List<FornitoreDto>>> Elenco(CasaDbContext db, bool? includiInattive, CancellationToken ct)
    {
        var query = db.Fornitori.AsNoTracking();
        if (includiInattive != true)
        {
            query = query.Where(f => f.Attiva);
        }

        var elenco = await query.OrderBy(f => f.Nome.ToLower()).ThenBy(f => f.Id).Select(Proiezione).ToListAsync(ct);
        return TypedResults.Ok(elenco);
    }

    private static async Task<Results<Ok<FornitoreDto>, ProblemHttpResult>> Dettaglio(
        CasaDbContext db, int id, CancellationToken ct)
    {
        var dto = await CaricaDtoAsync(db, id, ct);
        return dto is null ? NonTrovato() : TypedResults.Ok(dto);
    }

    private static async Task<Results<Created<FornitoreDto>, ProblemHttpResult>> Crea(
        CasaDbContext db, int abitazioneId, FornitoreRichiesta richiesta, CancellationToken ct)
    {
        var nome = richiesta.Nome.Trim();
        if (await NomeEsistenteAsync(db, nome, escludiId: null, ct))
        {
            return NomeDuplicato(nome);
        }

        var fornitore = new Fornitore { Nome = nome, Note = Pulisci(richiesta.Note) };
        db.Fornitori.Add(fornitore);
        if (!await SalvaAsync(db, ct))
        {
            return NomeDuplicato(nome);
        }

        var dto = (await CaricaDtoAsync(db, fornitore.Id, ct))!;
        return TypedResults.Created($"/api/v1/abitazioni/{abitazioneId}/fornitori/{fornitore.Id}", dto);
    }

    private static async Task<Results<Ok<FornitoreDto>, ProblemHttpResult>> Modifica(
        CasaDbContext db, int id, FornitoreRichiesta richiesta, CancellationToken ct)
    {
        var fornitore = await db.Fornitori.SingleOrDefaultAsync(f => f.Id == id, ct);
        if (fornitore is null)
        {
            return NonTrovato();
        }

        var nome = richiesta.Nome.Trim();
        if (await NomeEsistenteAsync(db, nome, escludiId: id, ct))
        {
            return NomeDuplicato(nome);
        }

        fornitore.Nome = nome;
        fornitore.Note = Pulisci(richiesta.Note);
        fornitore.Attiva = richiesta.Attiva ?? fornitore.Attiva;
        if (!await SalvaAsync(db, ct))
        {
            return NomeDuplicato(nome);
        }

        return TypedResults.Ok((await CaricaDtoAsync(db, id, ct))!);
    }

    /// <summary>Cancella il fornitore se mai usato (204), altrimenti lo disattiva e lo restituisce (200).</summary>
    private static async Task<Results<NoContent, Ok<FornitoreDto>, ProblemHttpResult>> Elimina(
        CasaDbContext db, IUsoAnagrafiche uso, int id, CancellationToken ct)
    {
        var fornitore = await db.Fornitori.SingleOrDefaultAsync(f => f.Id == id, ct);
        if (fornitore is null)
        {
            return NonTrovato();
        }

        if (await uso.FornitoreUsatoAsync(id, ct))
        {
            fornitore.Attiva = false;
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok((await CaricaDtoAsync(db, id, ct))!);
        }

        db.Fornitori.Remove(fornitore);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static string? Pulisci(string? testo) => string.IsNullOrWhiteSpace(testo) ? null : testo.Trim();

    private static Task<bool> NomeEsistenteAsync(CasaDbContext db, string nome, int? escludiId, CancellationToken ct)
    {
        var nomeMinuscolo = nome.ToLower();
        return db.Fornitori.AnyAsync(f => f.Nome.ToLower() == nomeMinuscolo && f.Id != escludiId, ct);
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

    private static Task<FornitoreDto?> CaricaDtoAsync(CasaDbContext db, int id, CancellationToken ct) =>
        db.Fornitori.AsNoTracking().Where(f => f.Id == id).Select(Proiezione).SingleOrDefaultAsync(ct);

    private static readonly System.Linq.Expressions.Expression<Func<Fornitore, FornitoreDto>> Proiezione =
        f => new FornitoreDto(f.Id, f.Nome, f.Note, f.Attiva);

    private static ProblemHttpResult NonTrovato() => Problemi.NonTrovato("Fornitore non trovato");

    private static ProblemHttpResult NomeDuplicato(string nome) =>
        Problemi.Conflitto($"Esiste già un fornitore \"{nome}\".");
}
