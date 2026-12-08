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
    bool Attiva,
    int? ModalitaPagamentoId,
    string? ModalitaPagamentoNome,
    int? FornitoreId,
    string? FornitoreNome,
    List<SogliaSpesaDto> Soglie,
    bool ImportoNascosto);

public sealed record SogliaSpesaDto(int Id, PeriodoSoglia Periodo, decimal Importo, short PercentualeAvviso);

/// <summary>Soglia nel body della categoria: con <c>Id</c> aggiorna una soglia esistente, senza la crea.</summary>
public sealed record SogliaSpesaRichiesta(PeriodoSoglia Periodo, decimal Importo, short PercentualeAvviso, int? Id = null);

/// <summary>
/// Body di creazione e modifica. <c>Ordine</c> nullo in creazione = in fondo; <c>Attiva</c> si usa solo in modifica.
/// <c>ModalitaPagamentoId</c> e <c>FornitoreId</c> nulli = nessuna modalità o fornitore abituale.
/// <c>ImportoNascosto</c> omesso = falso, anche in modifica. <c>Soglie</c> sostituisce l'elenco delle soglie:
/// nullo in creazione = nessuna, in modifica = invariate; vuoto = nessuna soglia.
/// </summary>
public sealed record CategoriaRichiesta(
    string Nome,
    TipoMovimento Tipo,
    string? Icona = null,
    string? Colore = null,
    short? Ordine = null,
    bool? Attiva = null,
    int? ModalitaPagamentoId = null,
    List<SogliaSpesaRichiesta>? Soglie = null,
    int? FornitoreId = null,
    bool ImportoNascosto = false);

public sealed class SogliaSpesaRichiestaValidator : AbstractValidator<SogliaSpesaRichiesta>
{
    public SogliaSpesaRichiestaValidator()
    {
        RuleFor(s => s.Periodo).IsInEnum().WithMessage("Il periodo di una soglia è Mensile o Annuale.");
        RuleFor(s => s.Importo)
            .GreaterThan(0).WithMessage("L'importo della soglia deve essere maggiore di zero.")
            .PrecisionScale(12, 2, ignoreTrailingZeros: true);
        RuleFor(s => s.PercentualeAvviso)
            .InclusiveBetween((short)1, (short)100).WithMessage("La percentuale di avviso va da 1 a 100.");
    }
}

public sealed class CategoriaRichiestaValidator : AbstractValidator<CategoriaRichiesta>
{
    public CategoriaRichiestaValidator()
    {
        RuleFor(r => r.Soglie)
            .Must(s => s!.Count <= SogliaSpesa.MassimoPerCategoria)
            .WithMessage($"Al massimo {SogliaSpesa.MassimoPerCategoria} soglie per categoria.")
            .Must(s => s!.Count == 0)
            .When(r => r.Tipo == TipoMovimento.Entrata, ApplyConditionTo.CurrentValidator)
            .WithMessage("Le soglie di spesa si definiscono solo per le categorie di uscita.")
            .Must(s => s!.Where(x => x.Id is not null).Select(x => x.Id).Distinct().Count()
                       == s!.Count(x => x.Id is not null))
            .WithMessage("La stessa soglia compare più volte.")
            .When(r => r.Soglie is not null);
        RuleForEach(r => r.Soglie).SetValidator(new SogliaSpesaRichiestaValidator());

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
            .Select(Proiezione)
            .ToListAsync(ct);
        return TypedResults.Ok(elenco);
    }

    private static async Task<Results<Ok<CategoriaDto>, ProblemHttpResult>> Dettaglio(
        CasaDbContext db, int id, CancellationToken ct)
    {
        var dto = await CaricaDtoAsync(db, id, ct);
        return dto is null ? NonTrovata() : TypedResults.Ok(dto);
    }

    private static async Task<Results<Created<CategoriaDto>, ProblemHttpResult, ValidationProblem>> Crea(
        CasaDbContext db, int abitazioneId, CategoriaRichiesta richiesta, CancellationToken ct)
    {
        if (await db.VerificaModalitaAbitualeAsync(richiesta.ModalitaPagamentoId, giaAssociata: null, ct) is { } errore)
        {
            return errore;
        }
        if (await db.VerificaFornitoreAsync(richiesta.FornitoreId, giaAssociato: null, ct) is { } erroreFornitore)
        {
            return erroreFornitore;
        }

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
            ModalitaPagamentoId = richiesta.ModalitaPagamentoId,
            FornitoreId = richiesta.FornitoreId,
            ImportoNascosto = richiesta.ImportoNascosto,
        };
        if (SostituisciSoglie(categoria, richiesta.Soglie ?? []) is { } sogliaEstranea)
        {
            return sogliaEstranea;
        }
        db.Categorie.Add(categoria);

        if (!await SalvaAsync(db, ct))
        {
            return NomeDuplicato(nome);
        }

        var dto = (await CaricaDtoAsync(db, categoria.Id, ct))!;
        return TypedResults.Created($"/api/v1/abitazioni/{abitazioneId}/categorie/{categoria.Id}", dto);
    }

    private static async Task<Results<Ok<CategoriaDto>, ProblemHttpResult, ValidationProblem>> Modifica(
        CasaDbContext db, IUsoAnagrafiche uso, int id, CategoriaRichiesta richiesta, CancellationToken ct)
    {
        var categoria = await db.Categorie.Include(c => c.Soglie).SingleOrDefaultAsync(c => c.Id == id, ct);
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

        // Soglie non inviate = invariate: diventando di entrata la categoria non può tenerle.
        if (richiesta.Soglie is null && richiesta.Tipo == TipoMovimento.Entrata && categoria.Soglie.Count > 0)
        {
            return Problemi.NonValido("soglie", "Le soglie di spesa si definiscono solo per le categorie di uscita.");
        }

        if (await db.VerificaModalitaAbitualeAsync(richiesta.ModalitaPagamentoId, categoria.ModalitaPagamentoId, ct) is { } errore)
        {
            return errore;
        }
        if (await db.VerificaFornitoreAsync(richiesta.FornitoreId, categoria.FornitoreId, ct) is { } erroreFornitore)
        {
            return erroreFornitore;
        }

        var nome = richiesta.Nome.Trim();
        if (await NomeEsistenteAsync(db, nome, richiesta.Tipo, escludiId: id, ct))
        {
            return NomeDuplicato(nome);
        }

        if (richiesta.Soglie is not null && SostituisciSoglie(categoria, richiesta.Soglie) is { } sogliaEstranea)
        {
            return sogliaEstranea;
        }

        categoria.Nome = nome;
        categoria.Tipo = richiesta.Tipo;
        categoria.Icona = richiesta.Icona;
        categoria.Colore = richiesta.Colore?.ToUpperInvariant();
        categoria.Ordine = richiesta.Ordine ?? categoria.Ordine;
        categoria.Attiva = richiesta.Attiva ?? categoria.Attiva;
        categoria.ModalitaPagamentoId = richiesta.ModalitaPagamentoId;
        categoria.FornitoreId = richiesta.FornitoreId;
        categoria.ImportoNascosto = richiesta.ImportoNascosto;

        if (!await SalvaAsync(db, ct))
        {
            return NomeDuplicato(nome);
        }

        return TypedResults.Ok((await CaricaDtoAsync(db, id, ct))!);
    }

    /// <summary>
    /// Porta le soglie della categoria a quelle richieste: aggiorna quelle con Id, crea quelle senza,
    /// elimina quelle non più presenti. Errore se un Id non è una soglia della categoria.
    /// </summary>
    private static ValidationProblem? SostituisciSoglie(Categoria categoria, List<SogliaSpesaRichiesta> richieste)
    {
        var esistenti = categoria.Soglie.ToDictionary(s => s.Id);
        if (richieste.FirstOrDefault(r => r.Id is { } sogliaId && !esistenti.ContainsKey(sogliaId)) is { } estranea)
        {
            return Problemi.NonValido("soglie", $"La soglia {estranea.Id} non appartiene alla categoria.");
        }

        var mantenute = richieste.Where(r => r.Id is not null).Select(r => r.Id!.Value).ToHashSet();
        categoria.Soglie.RemoveAll(s => !mantenute.Contains(s.Id));

        foreach (var richiesta in richieste)
        {
            var soglia = richiesta.Id is { } sogliaId ? esistenti[sogliaId] : new SogliaSpesa();
            soglia.Periodo = richiesta.Periodo;
            soglia.Importo = richiesta.Importo;
            soglia.PercentualeAvviso = richiesta.PercentualeAvviso;
            if (richiesta.Id is null)
            {
                categoria.Soglie.Add(soglia);
            }
        }
        return null;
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

    private static Task<CategoriaDto?> CaricaDtoAsync(CasaDbContext db, int id, CancellationToken ct) =>
        db.Categorie.AsNoTracking().Where(c => c.Id == id).Select(Proiezione).SingleOrDefaultAsync(ct);

    private static readonly System.Linq.Expressions.Expression<Func<Categoria, CategoriaDto>> Proiezione =
        c => new CategoriaDto(
            c.Id,
            c.Nome,
            c.Tipo,
            c.Icona,
            c.Colore,
            c.Ordine,
            c.DiSistema,
            c.Attiva,
            c.ModalitaPagamentoId,
            c.ModalitaPagamento == null ? null : c.ModalitaPagamento.Nome,
            c.FornitoreId,
            c.Fornitore == null ? null : c.Fornitore.Nome,
            c.Soglie
                .OrderBy(s => s.Id)
                .Select(s => new SogliaSpesaDto(s.Id, s.Periodo, s.Importo, s.PercentualeAvviso))
                .ToList(),
            c.ImportoNascosto);
}
