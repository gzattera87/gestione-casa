using Casa.Api.Abitazioni;
using Casa.Api.Comune;
using Casa.Domain;
using Casa.Infrastructure;
using Casa.Infrastructure.Anagrafiche;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Anagrafiche;

public sealed record CategoriaDto(
    int Id,
    string Nome,
    TipoMovimento Tipo,
    string? Icona,
    string? Colore,
    short Ordine,
    bool DiSistema,
    bool Attiva);

/// <summary>Body di creazione e modifica. <c>Ordine</c> nullo in creazione = in fondo; <c>Attiva</c> si usa solo in modifica.</summary>
public sealed record CategoriaRichiesta(
    string Nome,
    TipoMovimento Tipo,
    string? Icona = null,
    string? Colore = null,
    short? Ordine = null,
    bool? Attiva = null);

public sealed class CategoriaRichiestaValidator : AbstractValidator<CategoriaRichiesta>
{
    public CategoriaRichiestaValidator()
    {
        RuleFor(r => r.Nome)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Il nome è obbligatorio.")
            .MaximumLength(Categoria.LunghezzaNome);
        RuleFor(r => r.Tipo)
            .Must(t => t is TipoMovimento.Entrata or TipoMovimento.Uscita)
            .WithMessage("Il tipo di una categoria è Entrata o Uscita.");
        RuleFor(r => r.Icona).NomeIcona(Categoria.LunghezzaIcona);
        RuleFor(r => r.Colore)
            .Matches("^#[0-9A-Fa-f]{6}$").WithMessage("Il colore deve essere nel formato #RRGGBB.")
            .When(r => r.Colore is not null);
        RuleFor(r => r.Ordine).GreaterThanOrEqualTo((short)0).When(r => r.Ordine is not null);
    }
}

public sealed class CategorieEndpoints : IModuloAbitazione
{
    public void Map(RouteGroupBuilder abitazione)
    {
        var categorie = abitazione.MapGroup("/categorie").WithTags("Categorie");

        categorie.MapGet("/", Elenco).WithName("GetCategorie");
        categorie.MapGet("/{id:int}", Dettaglio).WithName("GetCategoria");
        categorie.MapPost("/", Crea).Valida<CategoriaRichiesta>();
        categorie.MapPut("/{id:int}", Modifica).Valida<CategoriaRichiesta>();
        categorie.MapDelete("/{id:int}", Elimina);
        categorie.MapPut("/ordine", Riordina).Valida<List<VoceOrdine>>();
    }

    private static async Task<Ok<List<CategoriaDto>>> Elenco(
        CasaDbContext db,
        TipoMovimento? tipo,
        bool? includiInattive,
        CancellationToken ct)
    {
        var query = db.Categorie.AsNoTracking();
        if (tipo is not null)
        {
            query = query.Where(c => c.Tipo == tipo);
        }
        if (includiInattive != true)
        {
            query = query.Where(c => c.Attiva);
        }

        var elenco = await query
            .OrderBy(c => c.Ordine)
            .ThenBy(c => c.Nome)
            .Select(c => ToDto(c))
            .ToListAsync(ct);
        return TypedResults.Ok(elenco);
    }

    private static async Task<Results<Ok<CategoriaDto>, ProblemHttpResult>> Dettaglio(
        CasaDbContext db, int id, CancellationToken ct)
    {
        var categoria = await db.Categorie.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct);
        return categoria is null ? NonTrovata() : TypedResults.Ok(ToDto(categoria));
    }

    private static async Task<Results<Created<CategoriaDto>, ProblemHttpResult>> Crea(
        CasaDbContext db, int abitazioneId, CategoriaRichiesta richiesta, CancellationToken ct)
    {
        var nome = richiesta.Nome.Trim();
        if (await NomeEsistenteAsync(db, nome, richiesta.Tipo, escludiId: null, ct))
        {
            return NomeDuplicato(nome);
        }

        var ordine = richiesta.Ordine ?? await ProssimoOrdineAsync(db, richiesta.Tipo, ct);
        var categoria = new Categoria
        {
            Nome = nome,
            Tipo = richiesta.Tipo,
            Icona = richiesta.Icona,
            Colore = richiesta.Colore?.ToUpperInvariant(),
            Ordine = ordine,
        };
        db.Categorie.Add(categoria);

        if (!await SalvaAsync(db, ct))
        {
            return NomeDuplicato(nome);
        }

        return TypedResults.Created($"/api/v1/abitazioni/{abitazioneId}/categorie/{categoria.Id}", ToDto(categoria));
    }

    private static async Task<Results<Ok<CategoriaDto>, ProblemHttpResult>> Modifica(
        CasaDbContext db, IUsoAnagrafiche uso, int id, CategoriaRichiesta richiesta, CancellationToken ct)
    {
        var categoria = await db.Categorie.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (categoria is null)
        {
            return NonTrovata();
        }

        if (richiesta.Tipo != categoria.Tipo)
        {
            if (categoria.DiSistema)
            {
                return Problemi.Conflitto("Il tipo di una categoria di sistema non si può cambiare.");
            }
            if (await uso.CategoriaUsataAsync(id, ct))
            {
                return Problemi.Conflitto("Il tipo di una categoria usata da movimenti non si può cambiare.");
            }
        }

        if (richiesta.Attiva == false && categoria.DiSistema)
        {
            return Problemi.Conflitto("Una categoria di sistema non si può disattivare.");
        }

        var nome = richiesta.Nome.Trim();
        if (await NomeEsistenteAsync(db, nome, richiesta.Tipo, escludiId: id, ct))
        {
            return NomeDuplicato(nome);
        }

        categoria.Nome = nome;
        categoria.Tipo = richiesta.Tipo;
        categoria.Icona = richiesta.Icona;
        categoria.Colore = richiesta.Colore?.ToUpperInvariant();
        categoria.Ordine = richiesta.Ordine ?? categoria.Ordine;
        categoria.Attiva = richiesta.Attiva ?? categoria.Attiva;

        if (!await SalvaAsync(db, ct))
        {
            return NomeDuplicato(nome);
        }

        return TypedResults.Ok(ToDto(categoria));
    }

    /// <summary>Cancella la categoria se mai usata, altrimenti la disattiva.</summary>
    private static async Task<Results<NoContent, ProblemHttpResult>> Elimina(
        CasaDbContext db, IUsoAnagrafiche uso, int id, CancellationToken ct)
    {
        var categoria = await db.Categorie.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (categoria is null)
        {
            return NonTrovata();
        }
        if (categoria.DiSistema)
        {
            return Problemi.Conflitto("Una categoria di sistema non si può eliminare.");
        }

        if (await uso.CategoriaUsataAsync(id, ct))
        {
            categoria.Attiva = false;
        }
        else
        {
            db.Categorie.Remove(categoria);
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ValidationProblem>> Riordina(
        CasaDbContext db, List<VoceOrdine> voci, CancellationToken ct)
    {
        var ids = voci.Select(v => v.Id).ToList();
        var categorie = await db.Categorie.Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);
        if (categorie.Count != ids.Count)
        {
            return Problemi.NonValido("id", "Una o più categorie non appartengono all'abitazione.");
        }

        foreach (var voce in voci)
        {
            categorie[voce.Id].Ordine = voce.Ordine;
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static Task<bool> NomeEsistenteAsync(
        CasaDbContext db, string nome, TipoMovimento tipo, int? escludiId, CancellationToken ct)
    {
        var nomeMinuscolo = nome.ToLower();
        return db.Categorie.AnyAsync(
            c => c.Tipo == tipo && c.Nome.ToLower() == nomeMinuscolo && c.Id != escludiId,
            ct);
    }

    private static async Task<short> ProssimoOrdineAsync(CasaDbContext db, TipoMovimento tipo, CancellationToken ct)
    {
        var massimo = await db.Categorie.Where(c => c.Tipo == tipo).MaxAsync(c => (short?)c.Ordine, ct);
        return massimo is null ? (short)0 : (short)Math.Min(massimo.Value + 1, short.MaxValue);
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

    private static ProblemHttpResult NonTrovata() => Problemi.NonTrovato("Categoria non trovata");

    private static ProblemHttpResult NomeDuplicato(string nome) =>
        Problemi.Conflitto($"Esiste già una categoria \"{nome}\" di questo tipo.");

    private static CategoriaDto ToDto(Categoria c) =>
        new(c.Id, c.Nome, c.Tipo, c.Icona, c.Colore, c.Ordine, c.DiSistema, c.Attiva);
}
