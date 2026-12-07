using Casa.Api.Abitazioni;
using Casa.Api.Comune;
using Casa.Domain;
using Casa.Infrastructure;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Utenze;

public sealed record UtenzaDto(
    int Id,
    string Nome,
    TipoUtenza Tipo,
    string? Fornitore,
    string? CodiceFornitura,
    UnitaMisura UnitaMisura,
    int? ModalitaPagamentoId,
    string? ModalitaPagamentoNome,
    bool Attiva);

/// <summary>
/// Body di creazione e modifica. <c>UnitaMisura</c> nulla = quella proposta per il tipo
/// (kWh luce, Smc gas, m³ acqua, nessuna altrimenti); <c>Attiva</c> si usa solo in modifica.
/// </summary>
public sealed record UtenzaRichiesta(
    string Nome,
    TipoUtenza Tipo,
    string? Fornitore = null,
    string? CodiceFornitura = null,
    UnitaMisura? UnitaMisura = null,
    int? ModalitaPagamentoId = null,
    bool? Attiva = null);

public sealed class UtenzaRichiestaValidator : AbstractValidator<UtenzaRichiesta>
{
    public UtenzaRichiestaValidator()
    {
        RuleFor(r => r.Nome)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Il nome è obbligatorio.")
            .MaximumLength(Utenza.LunghezzaNome);
        RuleFor(r => r.Tipo).IsInEnum();
        RuleFor(r => r.Fornitore).MaximumLength(Utenza.LunghezzaFornitore);
        RuleFor(r => r.CodiceFornitura).MaximumLength(Utenza.LunghezzaCodiceFornitura);
        RuleFor(r => r.UnitaMisura).IsInEnum().When(r => r.UnitaMisura is not null);
    }
}

public sealed class UtenzeEndpoints : IModuloAbitazione
{
    public void Map(RouteGroupBuilder abitazione)
    {
        var utenze = abitazione.MapGroup("/utenze").WithTags("Utenze");

        utenze.MapGet("/", Elenco).WithName("GetUtenze");
        utenze.MapGet("/{id:int}", Dettaglio).WithName("GetUtenza");
        utenze.MapPost("/", Crea).Valida<UtenzaRichiesta>();
        utenze.MapPut("/{id:int}", Modifica).Valida<UtenzaRichiesta>();
        utenze.MapDelete("/{id:int}", Elimina);
    }

    private static async Task<Ok<List<UtenzaDto>>> Elenco(CasaDbContext db, bool? includiInattive, CancellationToken ct)
    {
        var query = db.Utenze.AsNoTracking();
        if (includiInattive != true)
        {
            query = query.Where(u => u.Attiva);
        }

        var elenco = await query
            .OrderByDescending(u => u.Attiva)
            .ThenBy(u => u.Nome)
            .Select(Proiezione)
            .ToListAsync(ct);
        return TypedResults.Ok(elenco);
    }

    private static async Task<Results<Ok<UtenzaDto>, ProblemHttpResult>> Dettaglio(
        CasaDbContext db, int id, CancellationToken ct)
    {
        var dto = await CaricaDtoAsync(db, id, ct);
        return dto is null ? NonTrovata() : TypedResults.Ok(dto);
    }

    private static async Task<Results<Created<UtenzaDto>, ProblemHttpResult, ValidationProblem>> Crea(
        CasaDbContext db, int abitazioneId, UtenzaRichiesta richiesta, CancellationToken ct)
    {
        if (await VerificaModalitaAsync(db, richiesta.ModalitaPagamentoId, giaAssociata: null, ct) is { } errore)
        {
            return errore;
        }

        var nome = richiesta.Nome.Trim();
        if (await NomeEsistenteAsync(db, nome, escludiId: null, ct))
        {
            return NomeDuplicato(nome);
        }

        var utenza = new Utenza { Nome = nome };
        Applica(utenza, richiesta);
        db.Utenze.Add(utenza);

        if (!await SalvaAsync(db, ct))
        {
            return NomeDuplicato(nome);
        }

        var dto = (await CaricaDtoAsync(db, utenza.Id, ct))!;
        return TypedResults.Created($"/api/v1/abitazioni/{abitazioneId}/utenze/{utenza.Id}", dto);
    }

    private static async Task<Results<Ok<UtenzaDto>, ProblemHttpResult, ValidationProblem>> Modifica(
        CasaDbContext db, int id, UtenzaRichiesta richiesta, CancellationToken ct)
    {
        var utenza = await db.Utenze.SingleOrDefaultAsync(u => u.Id == id, ct);
        if (utenza is null)
        {
            return NonTrovata();
        }

        if (await VerificaModalitaAsync(db, richiesta.ModalitaPagamentoId, utenza.ModalitaPagamentoId, ct) is { } errore)
        {
            return errore;
        }

        var nome = richiesta.Nome.Trim();
        if (await NomeEsistenteAsync(db, nome, escludiId: id, ct))
        {
            return NomeDuplicato(nome);
        }

        utenza.Nome = nome;
        Applica(utenza, richiesta);
        utenza.Attiva = richiesta.Attiva ?? utenza.Attiva;

        if (!await SalvaAsync(db, ct))
        {
            return NomeDuplicato(nome);
        }

        return TypedResults.Ok((await CaricaDtoAsync(db, id, ct))!);
    }

    /// <summary>Cancella l'utenza se non ha bollette, altrimenti la disattiva: le bollette restano consultabili.</summary>
    private static async Task<Results<NoContent, ProblemHttpResult>> Elimina(CasaDbContext db, int id, CancellationToken ct)
    {
        var utenza = await db.Utenze.SingleOrDefaultAsync(u => u.Id == id, ct);
        if (utenza is null)
        {
            return NonTrovata();
        }

        if (await db.Bollette.AnyAsync(b => b.UtenzaId == id, ct))
        {
            utenza.Attiva = false;
        }
        else
        {
            db.Utenze.Remove(utenza);
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// La modalità abituale deve esistere nell'abitazione corrente (il filtro globale esclude le altre)
    /// ed essere attiva, salvo che sia quella già associata all'utenza.
    /// </summary>
    private static async Task<ValidationProblem?> VerificaModalitaAsync(
        CasaDbContext db, int? modalitaId, int? giaAssociata, CancellationToken ct)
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

    private static void Applica(Utenza utenza, UtenzaRichiesta richiesta)
    {
        utenza.Tipo = richiesta.Tipo;
        utenza.Fornitore = Pulisci(richiesta.Fornitore);
        utenza.CodiceFornitura = Pulisci(richiesta.CodiceFornitura);
        utenza.UnitaMisura = richiesta.UnitaMisura ?? Utenza.UnitaPredefinita(richiesta.Tipo);
        utenza.ModalitaPagamentoId = richiesta.ModalitaPagamentoId;
    }

    private static string? Pulisci(string? testo) => string.IsNullOrWhiteSpace(testo) ? null : testo.Trim();

    private static Task<bool> NomeEsistenteAsync(CasaDbContext db, string nome, int? escludiId, CancellationToken ct)
    {
        var nomeMinuscolo = nome.ToLower();
        return db.Utenze.AnyAsync(u => u.Nome.ToLower() == nomeMinuscolo && u.Id != escludiId, ct);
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

    private static Task<UtenzaDto?> CaricaDtoAsync(CasaDbContext db, int id, CancellationToken ct) =>
        db.Utenze.AsNoTracking().Where(u => u.Id == id).Select(Proiezione).SingleOrDefaultAsync(ct);

    private static readonly System.Linq.Expressions.Expression<Func<Utenza, UtenzaDto>> Proiezione =
        u => new UtenzaDto(
            u.Id,
            u.Nome,
            u.Tipo,
            u.Fornitore,
            u.CodiceFornitura,
            u.UnitaMisura,
            u.ModalitaPagamentoId,
            u.ModalitaPagamento == null ? null : u.ModalitaPagamento.Nome,
            u.Attiva);

    private static ProblemHttpResult NonTrovata() => Problemi.NonTrovato("Utenza non trovata");

    private static ProblemHttpResult NomeDuplicato(string nome) =>
        Problemi.Conflitto($"Esiste già un'utenza \"{nome}\".");
}
