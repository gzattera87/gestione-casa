using Casa.Api.Abitazioni;
using Casa.Api.Comune;
using Casa.Domain;
using Casa.Domain.Contesto;
using Casa.Infrastructure;
using Casa.Infrastructure.Anagrafiche;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Anagrafiche;

public sealed record ModalitaPagamentoDto(
    int Id,
    string Nome,
    TipoModalita Tipo,
    int? TitolareUtenteId,
    string? TitolareNome,
    int? ContoAddebitoId,
    decimal SaldoIniziale,
    DateOnly? DataSaldoIniziale,
    string? Icona,
    short Ordine,
    bool Predefinita,
    bool Attiva);

/// <summary>
/// Body di creazione e modifica. <c>Ordine</c> nullo in creazione = in fondo; <c>Attiva</c> si usa
/// solo in modifica. La predefinita si imposta con POST /{id}/predefinita.
/// </summary>
public sealed record ModalitaPagamentoRichiesta(
    string Nome,
    TipoModalita Tipo,
    int? TitolareUtenteId = null,
    int? ContoAddebitoId = null,
    decimal SaldoIniziale = 0,
    DateOnly? DataSaldoIniziale = null,
    string? Icona = null,
    short? Ordine = null,
    bool? Attiva = null);

public sealed class ModalitaPagamentoRichiestaValidator : AbstractValidator<ModalitaPagamentoRichiesta>
{
    public ModalitaPagamentoRichiestaValidator(CasaDbContext db, IAbitazioneCorrente abitazioneCorrente)
    {
        RuleFor(r => r.Nome)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Il nome è obbligatorio.")
            .MaximumLength(ModalitaPagamento.LunghezzaNome);
        RuleFor(r => r.Tipo).IsInEnum();
        RuleFor(r => r.Icona).NomeIcona(ModalitaPagamento.LunghezzaIcona);
        RuleFor(r => r.SaldoIniziale)
            .PrecisionScale(12, 2, ignoreTrailingZeros: true)
            .WithMessage("Il saldo iniziale ha al massimo 10 cifre intere e 2 decimali.");
        RuleFor(r => r.Ordine).GreaterThanOrEqualTo((short)0).When(r => r.Ordine is not null);

        // Il titolare è un membro dell'abitazione corrente.
        RuleFor(r => r.TitolareUtenteId)
            .MustAsync((utenteId, ct) => db.MembriAbitazione.AnyAsync(
                m => m.AbitazioneId == abitazioneCorrente.Id && m.UtenteId == utenteId, ct))
            .WithMessage("Il titolare deve essere un membro dell'abitazione.")
            .When(r => r.TitolareUtenteId is not null);

        // Carta → conto: solo una carta ha un conto di addebito, che è un Conto della stessa abitazione.
        RuleFor(r => r.ContoAddebitoId)
            .Null().WithMessage("Solo una modalità di tipo Carta può avere un conto di addebito.")
            .When(r => r.Tipo != TipoModalita.Carta);
        RuleFor(r => r.ContoAddebitoId)
            .MustAsync((contoId, ct) => db.ModalitaPagamento.AnyAsync(
                m => m.Id == contoId && m.Tipo == TipoModalita.Conto, ct))
            .WithMessage("Il conto di addebito deve essere una modalità di tipo Conto dell'abitazione.")
            .When(r => r.Tipo == TipoModalita.Carta && r.ContoAddebitoId is not null);
    }
}

public sealed class ModalitaPagamentoEndpoints : IModuloAbitazione
{
    public void Map(RouteGroupBuilder abitazione)
    {
        var modalita = abitazione.MapGroup("/modalita-pagamento").WithTags("Modalità di pagamento");

        modalita.MapGet("/", Elenco).WithName("GetModalitaPagamento");
        modalita.MapGet("/{id:int}", Dettaglio).WithName("GetModalitaPagamentoById");
        modalita.MapPost("/", Crea).Valida<ModalitaPagamentoRichiesta>();
        modalita.MapPut("/{id:int}", Modifica).Valida<ModalitaPagamentoRichiesta>();
        modalita.MapDelete("/{id:int}", Elimina);
        modalita.MapPut("/ordine", Riordina).Valida<List<VoceOrdine>>();
        modalita.MapPost("/{id:int}/predefinita", ImpostaPredefinita);
    }

    private static async Task<Ok<List<ModalitaPagamentoDto>>> Elenco(
        CasaDbContext db, bool? includiInattive, CancellationToken ct)
    {
        var query = db.ModalitaPagamento.AsNoTracking();
        if (includiInattive != true)
        {
            query = query.Where(m => m.Attiva);
        }

        var elenco = await query
            .OrderBy(m => m.Ordine)
            .ThenBy(m => m.Nome)
            .Select(Proiezione)
            .ToListAsync(ct);
        return TypedResults.Ok(elenco);
    }

    private static async Task<Results<Ok<ModalitaPagamentoDto>, ProblemHttpResult>> Dettaglio(
        CasaDbContext db, int id, CancellationToken ct)
    {
        var dto = await CaricaDtoAsync(db, id, ct);
        return dto is null ? NonTrovata() : TypedResults.Ok(dto);
    }

    private static async Task<Results<Created<ModalitaPagamentoDto>, ProblemHttpResult>> Crea(
        CasaDbContext db, int abitazioneId, ModalitaPagamentoRichiesta richiesta, CancellationToken ct)
    {
        var nome = richiesta.Nome.Trim();
        if (await NomeEsistenteAsync(db, nome, escludiId: null, ct))
        {
            return NomeDuplicato(nome);
        }

        var modalita = new ModalitaPagamento { Nome = nome };
        Applica(modalita, richiesta);
        modalita.Ordine = richiesta.Ordine ?? await ProssimoOrdineAsync(db, ct);
        db.ModalitaPagamento.Add(modalita);

        if (!await SalvaAsync(db, ct))
        {
            return NomeDuplicato(nome);
        }

        var dto = (await CaricaDtoAsync(db, modalita.Id, ct))!;
        return TypedResults.Created($"/api/v1/abitazioni/{abitazioneId}/modalita-pagamento/{modalita.Id}", dto);
    }

    private static async Task<Results<Ok<ModalitaPagamentoDto>, ProblemHttpResult, ValidationProblem>> Modifica(
        CasaDbContext db, int id, ModalitaPagamentoRichiesta richiesta, CancellationToken ct)
    {
        var modalita = await db.ModalitaPagamento.SingleOrDefaultAsync(m => m.Id == id, ct);
        if (modalita is null)
        {
            return NonTrovata();
        }

        if (richiesta.ContoAddebitoId == id)
        {
            return Problemi.NonValido("contoAddebitoId", "Una carta non può essere addebitata su sé stessa.");
        }
        if (modalita.Tipo == TipoModalita.Conto
            && richiesta.Tipo != TipoModalita.Conto
            && await db.ModalitaPagamento.AnyAsync(m => m.ContoAddebitoId == id, ct))
        {
            return Problemi.NonValido("tipo", "Il conto è collegato a una o più carte: non può cambiare tipo.");
        }

        var nome = richiesta.Nome.Trim();
        if (await NomeEsistenteAsync(db, nome, escludiId: id, ct))
        {
            return NomeDuplicato(nome);
        }

        modalita.Nome = nome;
        Applica(modalita, richiesta);
        modalita.Ordine = richiesta.Ordine ?? modalita.Ordine;
        modalita.Attiva = richiesta.Attiva ?? modalita.Attiva;
        if (!modalita.Attiva)
        {
            modalita.Predefinita = false;
        }

        if (!await SalvaAsync(db, ct))
        {
            return NomeDuplicato(nome);
        }

        return TypedResults.Ok((await CaricaDtoAsync(db, id, ct))!);
    }

    /// <summary>Cancella la modalità se mai usata, altrimenti la disattiva togliendo il flag di predefinita.</summary>
    private static async Task<Results<NoContent, ProblemHttpResult>> Elimina(
        CasaDbContext db, IUsoAnagrafiche uso, int id, CancellationToken ct)
    {
        var modalita = await db.ModalitaPagamento.SingleOrDefaultAsync(m => m.Id == id, ct);
        if (modalita is null)
        {
            return NonTrovata();
        }

        if (await uso.ModalitaPagamentoUsataAsync(id, ct))
        {
            modalita.Attiva = false;
            modalita.Predefinita = false;
        }
        else
        {
            db.ModalitaPagamento.Remove(modalita);
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ValidationProblem>> Riordina(
        CasaDbContext db, List<VoceOrdine> voci, CancellationToken ct)
    {
        var ids = voci.Select(v => v.Id).ToList();
        var modalita = await db.ModalitaPagamento.Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id, ct);
        if (modalita.Count != ids.Count)
        {
            return Problemi.NonValido("id", "Una o più modalità non appartengono all'abitazione.");
        }

        foreach (var voce in voci)
        {
            modalita[voce.Id].Ordine = voce.Ordine;
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// Rende predefinita la modalità togliendo il flag alla precedente, in un'unica transazione.
    /// L'indice UNIQUE parziale garantisce comunque una sola predefinita per abitazione.
    /// </summary>
    private static async Task<Results<NoContent, ProblemHttpResult>> ImpostaPredefinita(
        CasaDbContext db, TimeProvider timeProvider, int id, CancellationToken ct)
    {
        var modalita = await db.ModalitaPagamento.SingleOrDefaultAsync(m => m.Id == id, ct);
        if (modalita is null)
        {
            return NonTrovata();
        }
        if (!modalita.Attiva)
        {
            return Problemi.Conflitto("Una modalità disattivata non può essere predefinita.");
        }
        if (modalita.Predefinita)
        {
            return TypedResults.NoContent();
        }

        try
        {
            await using var transazione = await db.Database.BeginTransactionAsync(ct);
            var adesso = timeProvider.GetUtcNow();
            // ExecuteUpdate rispetta il filtro globale: tocca solo l'abitazione corrente.
            await db.ModalitaPagamento
                .Where(m => m.Predefinita && m.Id != id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(m => m.Predefinita, false)
                    .SetProperty(m => m.ModificatoIl, adesso), ct);

            modalita.Predefinita = true;
            await db.SaveChangesAsync(ct);
            await transazione.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsViolazioneUnicita())
        {
            return Problemi.Conflitto("La predefinita è stata cambiata da un'altra richiesta: riprovare.");
        }

        return TypedResults.NoContent();
    }

    private static void Applica(ModalitaPagamento modalita, ModalitaPagamentoRichiesta richiesta)
    {
        modalita.Tipo = richiesta.Tipo;
        modalita.TitolareUtenteId = richiesta.TitolareUtenteId;
        modalita.ContoAddebitoId = richiesta.Tipo == TipoModalita.Carta ? richiesta.ContoAddebitoId : null;
        modalita.SaldoIniziale = richiesta.SaldoIniziale;
        modalita.DataSaldoIniziale = richiesta.DataSaldoIniziale;
        modalita.Icona = richiesta.Icona;
    }

    private static Task<bool> NomeEsistenteAsync(CasaDbContext db, string nome, int? escludiId, CancellationToken ct)
    {
        var nomeMinuscolo = nome.ToLower();
        return db.ModalitaPagamento.AnyAsync(m => m.Nome.ToLower() == nomeMinuscolo && m.Id != escludiId, ct);
    }

    private static async Task<short> ProssimoOrdineAsync(CasaDbContext db, CancellationToken ct)
    {
        var massimo = await db.ModalitaPagamento.MaxAsync(m => (short?)m.Ordine, ct);
        return massimo is null ? (short)0 : (short)Math.Min(massimo.Value + 1, short.MaxValue);
    }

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

    private static Task<ModalitaPagamentoDto?> CaricaDtoAsync(CasaDbContext db, int id, CancellationToken ct) =>
        db.ModalitaPagamento.AsNoTracking().Where(m => m.Id == id).Select(Proiezione).SingleOrDefaultAsync(ct);

    private static readonly System.Linq.Expressions.Expression<Func<ModalitaPagamento, ModalitaPagamentoDto>> Proiezione =
        m => new ModalitaPagamentoDto(
            m.Id,
            m.Nome,
            m.Tipo,
            m.TitolareUtenteId,
            m.Titolare == null ? null : (m.Titolare.NomeVisualizzato ?? m.Titolare.Email),
            m.ContoAddebitoId,
            m.SaldoIniziale,
            m.DataSaldoIniziale,
            m.Icona,
            m.Ordine,
            m.Predefinita,
            m.Attiva);

    private static ProblemHttpResult NonTrovata() => Problemi.NonTrovato("Modalità di pagamento non trovata");

    private static ProblemHttpResult NomeDuplicato(string nome) =>
        Problemi.Conflitto($"Esiste già una modalità di pagamento \"{nome}\".");
}
