using Casa.Api.Abitazioni;
using Casa.Api.Comune;
using Casa.Domain;
using Casa.Domain.Contesto;
using Casa.Infrastructure;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.ListaSpesa;

// Il namespace del modulo si chiama come l'entità: l'alias toglie l'ambiguità.
using ListaSpesa = Casa.Domain.ListaSpesa;

/// <summary>Riga dell'elenco delle liste, con i conteggi degli articoli.</summary>
public sealed record ListaSpesaRiepilogoDto(int Id, string Nome, int DaAcquistare, int Totale);

public sealed record ArticoloSpesaDto(
    int Id,
    string Nome,
    string? Quantita,
    string? Nota,
    bool Acquistato,
    DateTimeOffset? AcquistatoIl,
    string? AcquistatoDaNome,
    string CreatoDaNome);

/// <summary>Articoli già nell'ordine da mostrare: da acquistare, poi acquistati dal più recente.</summary>
public sealed record ListaSpesaDto(int Id, string Nome, List<ArticoloSpesaDto> Articoli);

public sealed record ListaSpesaRichiesta(string Nome);

public sealed record ArticoloSpesaRichiesta(string Nome, string? Quantita = null, string? Nota = null);

public sealed record AcquistatoRichiesta(bool Acquistato);

public sealed record RimozioneAcquistatiDto(int Rimossi);

public sealed class ListaSpesaRichiestaValidator : AbstractValidator<ListaSpesaRichiesta>
{
    public ListaSpesaRichiestaValidator()
    {
        RuleFor(r => r.Nome)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Il nome è obbligatorio.")
            .Must(n => n is null || n.Trim().Length <= ListaSpesa.LunghezzaNome)
            .WithMessage($"Il nome ha al massimo {ListaSpesa.LunghezzaNome} caratteri.");
    }
}

public sealed class ArticoloSpesaRichiestaValidator : AbstractValidator<ArticoloSpesaRichiesta>
{
    public ArticoloSpesaRichiestaValidator()
    {
        // Le lunghezze valgono sul testo che si salva, cioè senza spazi ai lati.
        RuleFor(r => r.Nome)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Il nome è obbligatorio.")
            .Must(n => n is null || n.Trim().Length <= ArticoloSpesa.LunghezzaNome)
            .WithMessage($"Il nome ha al massimo {ArticoloSpesa.LunghezzaNome} caratteri.");
        RuleFor(r => r.Quantita)
            .Must(q => q is null || q.Trim().Length <= ArticoloSpesa.LunghezzaQuantita)
            .WithMessage($"La quantità ha al massimo {ArticoloSpesa.LunghezzaQuantita} caratteri.");
        RuleFor(r => r.Nota)
            .Must(n => n is null || n.Trim().Length <= ArticoloSpesa.LunghezzaNota)
            .WithMessage($"La nota ha al massimo {ArticoloSpesa.LunghezzaNota} caratteri.");
    }
}

/// <summary>
/// /api/v1/abitazioni/{abitazioneId}/liste-spesa: liste della spesa condivise, lette e modificate
/// da tutti i membri.
/// </summary>
public sealed class ListaSpesaEndpoints : IModuloAbitazione
{
    public void Map(RouteGroupBuilder abitazione)
    {
        var liste = abitazione.MapGroup("/liste-spesa").WithTags("ListaSpesa");

        liste.MapGet("/", Elenco).WithName("GetListeSpesa");
        liste.MapPost("/", Crea).Valida<ListaSpesaRichiesta>();
        liste.MapGet("/{listaId:int}", Dettaglio).WithName("GetListaSpesa");
        liste.MapPut("/{listaId:int}", Rinomina).Valida<ListaSpesaRichiesta>();
        liste.MapDelete("/{listaId:int}", Elimina);
        liste.MapPost("/{listaId:int}/articoli", CreaArticolo).Valida<ArticoloSpesaRichiesta>();
        liste.MapPut("/{listaId:int}/articoli/{id:int}", ModificaArticolo).Valida<ArticoloSpesaRichiesta>();
        liste.MapDelete("/{listaId:int}/articoli/{id:int}", EliminaArticolo);
        liste.MapPut("/{listaId:int}/articoli/{id:int}/acquistato", ImpostaAcquistato);
        liste.MapDelete("/{listaId:int}/articoli/acquistati", RimuoviAcquistati);
    }

    private static async Task<Ok<List<ListaSpesaRiepilogoDto>>> Elenco(CasaDbContext db, CancellationToken ct) =>
        TypedResults.Ok(await db.ListeSpesa.AsNoTracking()
            .OrderBy(l => l.Nome.ToLower())
            .ThenBy(l => l.Id)
            .Select(Riepilogo)
            .ToListAsync(ct));

    private static async Task<Results<Ok<ListaSpesaDto>, ProblemHttpResult>> Dettaglio(
        CasaDbContext db, int listaId, CancellationToken ct)
    {
        var lista = await db.ListeSpesa.AsNoTracking()
            .Where(l => l.Id == listaId)
            .Select(l => new { l.Id, l.Nome })
            .SingleOrDefaultAsync(ct);
        if (lista is null)
        {
            return ListaNonTrovata();
        }

        var articoli = await db.ArticoliSpesa.AsNoTracking()
            .Where(a => a.ListaSpesaId == listaId)
            .OrderBy(a => a.AcquistatoIl != null)
            .ThenByDescending(a => a.AcquistatoIl)
            .ThenBy(a => a.Id)
            .Select(Proiezione)
            .ToListAsync(ct);

        return TypedResults.Ok(new ListaSpesaDto(lista.Id, lista.Nome, articoli));
    }

    private static async Task<Results<Created<ListaSpesaRiepilogoDto>, ProblemHttpResult>> Crea(
        CasaDbContext db,
        IUtenteCorrente utenteCorrente,
        int abitazioneId,
        ListaSpesaRichiesta richiesta,
        CancellationToken ct)
    {
        var nome = richiesta.Nome.Trim();
        if (await NomeListaEsistenteAsync(db, nome, escludiId: null, ct))
        {
            return NomeListaDuplicato();
        }

        var lista = new ListaSpesa { Nome = nome, CreatoDaUtenteId = utenteCorrente.Id };
        db.ListeSpesa.Add(lista);
        if (!await SalvaAsync(db, ct))
        {
            return NomeListaDuplicato();
        }

        return TypedResults.Created(
            $"/api/v1/abitazioni/{abitazioneId}/liste-spesa/{lista.Id}",
            new ListaSpesaRiepilogoDto(lista.Id, lista.Nome, 0, 0));
    }

    private static async Task<Results<Ok<ListaSpesaRiepilogoDto>, ProblemHttpResult>> Rinomina(
        CasaDbContext db, int listaId, ListaSpesaRichiesta richiesta, CancellationToken ct)
    {
        var lista = await db.ListeSpesa.SingleOrDefaultAsync(l => l.Id == listaId, ct);
        if (lista is null)
        {
            return ListaNonTrovata();
        }

        var nome = richiesta.Nome.Trim();
        if (await NomeListaEsistenteAsync(db, nome, escludiId: listaId, ct))
        {
            return NomeListaDuplicato();
        }

        lista.Nome = nome;
        if (!await SalvaAsync(db, ct))
        {
            return NomeListaDuplicato();
        }

        return TypedResults.Ok(await db.ListeSpesa.AsNoTracking()
            .Where(l => l.Id == listaId)
            .Select(Riepilogo)
            .SingleAsync(ct));
    }

    /// <summary>Elimina la lista; gli articoli li cancella la cascata del database.</summary>
    private static async Task<Results<NoContent, ProblemHttpResult>> Elimina(
        CasaDbContext db, int listaId, CancellationToken ct)
    {
        var eliminate = await db.ListeSpesa.Where(l => l.Id == listaId).ExecuteDeleteAsync(ct);
        return eliminate == 0 ? ListaNonTrovata() : TypedResults.NoContent();
    }

    private static async Task<Results<Created<ArticoloSpesaDto>, ProblemHttpResult>> CreaArticolo(
        CasaDbContext db,
        IUtenteCorrente utenteCorrente,
        int abitazioneId,
        int listaId,
        ArticoloSpesaRichiesta richiesta,
        CancellationToken ct)
    {
        // Il filtro globale esclude le liste delle altre abitazioni.
        if (!await db.ListeSpesa.AnyAsync(l => l.Id == listaId, ct))
        {
            return ListaNonTrovata();
        }

        var nome = richiesta.Nome.Trim();
        if (await OmonimoDaAcquistareAsync(db, listaId, nome, escludiId: null, ct) is { } omonimo)
        {
            return ArticoloDuplicato(omonimo);
        }

        var articolo = new ArticoloSpesa
        {
            ListaSpesaId = listaId,
            Nome = nome,
            Quantita = Pulisci(richiesta.Quantita),
            Nota = Pulisci(richiesta.Nota),
            CreatoDaUtenteId = utenteCorrente.Id,
        };
        db.ArticoliSpesa.Add(articolo);
        if (!await SalvaAsync(db, ct))
        {
            return ArticoloDuplicato(nome);
        }

        return TypedResults.Created(
            $"/api/v1/abitazioni/{abitazioneId}/liste-spesa/{listaId}/articoli/{articolo.Id}",
            await CaricaDtoAsync(db, articolo.Id, ct));
    }

    private static async Task<Results<Ok<ArticoloSpesaDto>, ProblemHttpResult>> ModificaArticolo(
        CasaDbContext db, int listaId, int id, ArticoloSpesaRichiesta richiesta, CancellationToken ct)
    {
        var articolo = await CaricaArticoloAsync(db, listaId, id, ct);
        if (articolo is null)
        {
            return ArticoloNonTrovato();
        }

        // Un articolo acquistato che tiene il suo nome non si scontra con un omonimo aggiunto dopo.
        var nome = richiesta.Nome.Trim();
        var rinominato = !string.Equals(nome, articolo.Nome, StringComparison.OrdinalIgnoreCase);
        if ((rinominato || !articolo.Acquistato)
            && await OmonimoDaAcquistareAsync(db, listaId, nome, escludiId: id, ct) is { } omonimo)
        {
            return ArticoloDuplicato(omonimo);
        }

        articolo.Nome = nome;
        articolo.Quantita = Pulisci(richiesta.Quantita);
        articolo.Nota = Pulisci(richiesta.Nota);
        if (!await SalvaAsync(db, ct))
        {
            return ArticoloDuplicato(nome);
        }

        return TypedResults.Ok(await CaricaDtoAsync(db, id, ct));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> EliminaArticolo(
        CasaDbContext db, int listaId, int id, CancellationToken ct)
    {
        var eliminati = await db.ArticoliSpesa
            .Where(a => a.Id == id && a.ListaSpesaId == listaId)
            .ExecuteDeleteAsync(ct);
        return eliminati == 0 ? ArticoloNonTrovato() : TypedResults.NoContent();
    }

    /// <summary>Spunta o annulla la spunta. Impostare lo stato già presente non cambia nulla.</summary>
    private static async Task<Results<Ok<ArticoloSpesaDto>, ProblemHttpResult>> ImpostaAcquistato(
        CasaDbContext db,
        IUtenteCorrente utenteCorrente,
        TimeProvider orologio,
        int listaId,
        int id,
        AcquistatoRichiesta richiesta,
        CancellationToken ct)
    {
        var articolo = await CaricaArticoloAsync(db, listaId, id, ct);
        if (articolo is null)
        {
            return ArticoloNonTrovato();
        }

        if (richiesta.Acquistato)
        {
            articolo.SegnaAcquistato(utenteCorrente.Id, orologio.GetUtcNow());
        }
        else if (articolo.Acquistato)
        {
            if (await OmonimoDaAcquistareAsync(db, listaId, articolo.Nome, escludiId: id, ct) is { } omonimo)
            {
                return ArticoloDuplicato(omonimo);
            }

            articolo.SegnaDaAcquistare();
        }

        if (!await SalvaAsync(db, ct))
        {
            return ArticoloDuplicato(articolo.Nome);
        }

        return TypedResults.Ok(await CaricaDtoAsync(db, id, ct));
    }

    private static async Task<Results<Ok<RimozioneAcquistatiDto>, ProblemHttpResult>> RimuoviAcquistati(
        CasaDbContext db, int listaId, CancellationToken ct)
    {
        if (!await db.ListeSpesa.AnyAsync(l => l.Id == listaId, ct))
        {
            return ListaNonTrovata();
        }

        var rimossi = await db.ArticoliSpesa
            .Where(a => a.ListaSpesaId == listaId && a.AcquistatoIl != null)
            .ExecuteDeleteAsync(ct);
        return TypedResults.Ok(new RimozioneAcquistatiDto(rimossi));
    }

    private static Task<bool> NomeListaEsistenteAsync(CasaDbContext db, string nome, int? escludiId, CancellationToken ct)
    {
        var nomeMinuscolo = nome.ToLower();
        return db.ListeSpesa.AnyAsync(l => l.Nome.ToLower() == nomeMinuscolo && l.Id != escludiId, ct);
    }

    /// <summary>Nome dell'articolo da acquistare della lista che si chiama allo stesso modo, o null.</summary>
    private static Task<string?> OmonimoDaAcquistareAsync(
        CasaDbContext db, int listaId, string nome, int? escludiId, CancellationToken ct)
    {
        var nomeMinuscolo = nome.ToLower();
        return db.ArticoliSpesa
            .Where(a => a.ListaSpesaId == listaId && a.AcquistatoIl == null && a.Id != escludiId
                && a.Nome.ToLower() == nomeMinuscolo)
            .Select(a => a.Nome)
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>L'articolo si raggiunge solo dalla sua lista (l'abitazione la filtra il DbContext).</summary>
    private static Task<ArticoloSpesa?> CaricaArticoloAsync(CasaDbContext db, int listaId, int id, CancellationToken ct) =>
        db.ArticoliSpesa.SingleOrDefaultAsync(a => a.Id == id && a.ListaSpesaId == listaId, ct);

    private static Task<ArticoloSpesaDto> CaricaDtoAsync(CasaDbContext db, int id, CancellationToken ct) =>
        db.ArticoliSpesa.AsNoTracking().Where(a => a.Id == id).Select(Proiezione).SingleAsync(ct);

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

    private static string? Pulisci(string? testo) => string.IsNullOrWhiteSpace(testo) ? null : testo.Trim();

    private static readonly System.Linq.Expressions.Expression<Func<ListaSpesa, ListaSpesaRiepilogoDto>> Riepilogo =
        l => new ListaSpesaRiepilogoDto(
            l.Id, l.Nome, l.Articoli.Count(a => a.AcquistatoIl == null), l.Articoli.Count);

    private static readonly System.Linq.Expressions.Expression<Func<ArticoloSpesa, ArticoloSpesaDto>> Proiezione =
        a => new ArticoloSpesaDto(
            a.Id,
            a.Nome,
            a.Quantita,
            a.Nota,
            a.AcquistatoIl != null,
            a.AcquistatoIl,
            a.AcquistatoDa == null ? null : a.AcquistatoDa.NomeVisualizzato ?? a.AcquistatoDa.Email,
            a.CreatoDa.NomeVisualizzato ?? a.CreatoDa.Email);

    private static ProblemHttpResult ListaNonTrovata() => Problemi.NonTrovato("Lista non trovata");

    private static ProblemHttpResult ArticoloNonTrovato() => Problemi.NonTrovato("Articolo non trovato");

    private static ProblemHttpResult NomeListaDuplicato() => Problemi.Conflitto("Esiste già una lista con questo nome.");

    private static ProblemHttpResult ArticoloDuplicato(string nome) => Problemi.Conflitto($"{nome} è già nella lista.");
}
