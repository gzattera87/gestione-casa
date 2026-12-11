using Casa.Api.Abitazioni;
using Casa.Api.Comune;
using Casa.Api.Soglie;
using Casa.Domain;
using Casa.Domain.Contesto;
using Casa.Infrastructure;
using Casa.Infrastructure.Movimenti;
using Casa.Infrastructure.Ripartizione;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Movimenti;

public sealed record MovimentoDto(
    int Id,
    TipoMovimento Tipo,
    DateOnly Data,
    decimal Importo,
    int? CategoriaId,
    string? CategoriaNome,
    int ModalitaPagamentoId,
    string ModalitaNome,
    int? ModalitaDestinazioneId,
    string? ModalitaDestinazioneNome,
    int CreatoDaUtenteId,
    string CreatoDaNome,
    string? Descrizione,
    DateTimeOffset CreatoIl,
    DateTimeOffset ModificatoIl,
    int? BollettaId = null,
    int? MovimentoRicorrenteId = null,
    string? RicorrenzaNome = null,
    int? PagatoDaUtenteId = null,
    string? PagatoDaNome = null,
    DivisioneSpesa? Divisione = null,
    int? FornitoreId = null,
    string? FornitoreNome = null,
    bool ImportoNascosto = false,
    // Saldo di una voce dare/avere: l'Id della voce non si espone, è personale.
    bool DaDareAvere = false)
{
    /// <summary>Quote dei membri se l'uscita è ripartita, in ordine di <c>UtenteId</c>.</summary>
    public List<QuotaMovimentoDto> Quote { get; init; } = [];

    /// <summary>Soglie di spesa raggiunte: valorizzato solo in creazione e modifica.</summary>
    public List<AvvisoSogliaDto> AvvisiSoglia { get; init; } = [];
}

/// <summary>Movimenti di un mese con i totali (dei soli movimenti filtrati). I giroconti non sono né entrate né uscite.</summary>
/// <summary>Parte di un'uscita ripartita a carico di un membro.</summary>
public sealed record QuotaMovimentoDto(int UtenteId, string Nome, decimal Importo);

public sealed record MovimentiMeseDto(
    int Anno,
    int Mese,
    List<MovimentoDto> Movimenti,
    decimal TotaleEntrate,
    decimal TotaleUscite,
    decimal Saldo);

/// <summary>
/// Body di creazione e modifica. Per il giroconto <c>ModalitaPagamentoId</c> è l'origine.
/// Ripartizione (solo uscite, con ripartizione attiva): <c>PagatoDa</c> assente = proposta dalla modalità,
/// <c>{ utenteId: null }</c> = soldi comuni; <c>Quote</c> solo con la divisione personalizzata.
/// <c>ChiaveClient</c> rende la creazione idempotente; in modifica è ignorata.
/// </summary>
public sealed record MovimentoRichiesta(
    TipoMovimento Tipo,
    DateOnly Data,
    decimal Importo,
    int? CategoriaId,
    int ModalitaPagamentoId,
    int? ModalitaDestinazioneId = null,
    string? Descrizione = null,
    PagatoDaRichiesta? PagatoDa = null,
    DivisioneSpesa? Divisione = null,
    List<QuotaRichiesta>? Quote = null,
    Guid? ChiaveClient = null,
    int? FornitoreId = null) : IDatiMovimento
{
    public DatiRipartizione Ripartizione() => new(PagatoDa, Divisione, Quote);
}

public sealed class MovimentoRichiestaValidator : AbstractValidator<MovimentoRichiesta>
{
    public MovimentoRichiestaValidator()
    {
        RuleFor(r => r.Data).NotEqual(default(DateOnly)).WithMessage("La data è obbligatoria.");
        Include(new DatiMovimentoValidator());

        RuleFor(r => r.Divisione).IsInEnum();
        RuleFor(r => r.Quote)
            .Null()
            .When(r => r.Divisione != DivisioneSpesa.Personalizzata)
            .WithMessage("Le quote si indicano solo con la divisione personalizzata.");
        RuleForEach(r => r.Quote).ChildRules(q =>
            q.RuleFor(x => x.Importo)
                .GreaterThanOrEqualTo(0).WithMessage("Le quote non possono essere negative.")
                .PrecisionScale(12, 2, ignoreTrailingZeros: true).WithMessage("Le quote sono al centesimo."));
    }
}

public sealed class MovimentiEndpoints : IModuloAbitazione
{
    public void Map(RouteGroupBuilder abitazione)
    {
        var movimenti = abitazione.MapGroup("/movimenti").WithTags("Movimenti");

        movimenti.MapGet("/", Elenco).WithName("GetMovimenti");
        movimenti.MapGet("/{id:int}", Dettaglio).WithName("GetMovimento");
        movimenti.MapPost("/", Crea).Valida<MovimentoRichiesta>();
        movimenti.MapPut("/{id:int}", Modifica).Valida<MovimentoRichiesta>();
        movimenti.MapDelete("/{id:int}", Elimina);
    }

    private static async Task<Results<Ok<MovimentiMeseDto>, ValidationProblem>> Elenco(
        CasaDbContext db,
        IUtenteCorrente utenteCorrente,
        TimeProvider timeProvider,
        int? anno,
        int? mese,
        TipoMovimento? tipo,
        int? categoriaId,
        int? modalitaId,
        int? creatoDa,
        int? fornitoreId,
        string? testo,
        CancellationToken ct)
    {
        var oggi = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        var a = anno ?? oggi.Year;
        var m = mese ?? oggi.Month;
        if (m is < 1 or > 12 || a is < 1900 or > 9999)
        {
            return Problemi.NonValido("mese", "Mese o anno non validi.");
        }

        var inizio = new DateOnly(a, m, 1);
        var fine = inizio.AddMonths(1);
        // Le entrate di altri non compaiono né nell'elenco né nei totali.
        var query = db.Movimenti.AsNoTracking()
            .Where(VisibilitaEntrate.Visibile(utenteCorrente.Id))
            .Where(x => x.Data >= inizio && x.Data < fine);

        if (tipo is not null)
        {
            query = query.Where(x => x.Tipo == tipo);
        }
        if (categoriaId is not null)
        {
            query = query.Where(x => x.CategoriaId == categoriaId);
        }
        if (modalitaId is not null)
        {
            query = query.Where(x => x.ModalitaPagamentoId == modalitaId || x.ModalitaDestinazioneId == modalitaId);
        }
        if (fornitoreId is not null)
        {
            query = query.Where(x => x.FornitoreId == fornitoreId);
        }
        if (creatoDa is not null)
        {
            query = query.Where(x => x.CreatoDaUtenteId == creatoDa);
        }
        if (!string.IsNullOrWhiteSpace(testo))
        {
            var pattern = $"%{EscapeLike(testo.Trim())}%";
            query = query.Where(x => x.Descrizione != null && EF.Functions.ILike(x.Descrizione, pattern, "\\"));
        }

        var elenco = await query
            .OrderByDescending(x => x.Data)
            .ThenByDescending(x => x.Id)
            .Select(Proiezione)
            .ToListAsync(ct);

        var totali = await query
            .Where(x => x.Tipo != TipoMovimento.Giroconto)
            .GroupBy(x => x.Tipo)
            .Select(g => new { Tipo = g.Key, Totale = g.Sum(x => x.Importo) })
            .ToDictionaryAsync(t => t.Tipo, t => t.Totale, ct);

        var entrate = totali.GetValueOrDefault(TipoMovimento.Entrata);
        var uscite = totali.GetValueOrDefault(TipoMovimento.Uscita);
        return TypedResults.Ok(new MovimentiMeseDto(a, m, elenco, entrate, uscite, entrate - uscite));
    }

    private static async Task<Results<Ok<MovimentoDto>, ProblemHttpResult>> Dettaglio(
        CasaDbContext db, IUtenteCorrente utenteCorrente, int id, CancellationToken ct)
    {
        var dto = await CaricaDtoAsync(db, id, utenteCorrente.Id, ct);
        return dto is null ? NonTrovato() : TypedResults.Ok(dto);
    }

    /// <summary>
    /// Con <c>ChiaveClient</c> la creazione è idempotente: se l'abitazione ha già un movimento con quella chiave
    /// risponde 200 con quel movimento, senza confrontare il body (la chiave identifica il tentativo).
    /// </summary>
    private static async Task<Results<Created<MovimentoDto>, Ok<MovimentoDto>, ValidationProblem>> Crea(
        CasaDbContext db,
        IUtenteCorrente utenteCorrente,
        IAvvisiSoglia avvisiSoglia,
        RipartizioneMovimenti ripartizione,
        int abitazioneId,
        MovimentoRichiesta richiesta,
        CancellationToken ct)
    {
        if (await GiaRegistratoAsync(db, richiesta.ChiaveClient, ct) is { } esistente)
        {
            return TypedResults.Ok(esistente);
        }

        var errori = await VerificaRiferimentiAsync(db, richiesta, esistente: null, utenteCorrente.Id, ct);
        if (errori.Count > 0)
        {
            return TypedResults.ValidationProblem(errori);
        }

        var movimento = new Movimento { CreatoDaUtenteId = utenteCorrente.Id };
        Applica(movimento, richiesta);
        errori = await ripartizione.ApplicaAsync(movimento, richiesta.Ripartizione(), ct);
        if (errori.Count > 0)
        {
            return TypedResults.ValidationProblem(errori);
        }
        movimento.ChiaveClient = richiesta.ChiaveClient;
        db.Movimenti.Add(movimento);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (richiesta.ChiaveClient is not null && ex.IsViolazioneUnicita())
        {
            // Invio concorrente con la stessa chiave: l'ha registrato l'altra richiesta.
            db.ChangeTracker.Clear();
            if (await GiaRegistratoAsync(db, richiesta.ChiaveClient, ct) is { } concorrente)
            {
                return TypedResults.Ok(concorrente);
            }
            throw;
        }

        var dto = (await CaricaDtoAsync(db, movimento.Id, utenteCorrente.Id, ct))! with
        {
            AvvisiSoglia = await avvisiSoglia.CalcolaAsync(movimento.CategoriaId, movimento.Tipo, movimento.Data, ct),
        };
        return TypedResults.Created($"/api/v1/abitazioni/{abitazioneId}/movimenti/{movimento.Id}", dto);
    }

    /// <summary>
    /// Qualsiasi membro modifica qualsiasi movimento dell'abitazione, tranne le entrate di altri (404);
    /// l'autore resta quello originale.
    /// </summary>
    private static async Task<Results<Ok<MovimentoDto>, ProblemHttpResult, ValidationProblem>> Modifica(
        CasaDbContext db,
        IUtenteCorrente utenteCorrente,
        IAvvisiSoglia avvisiSoglia,
        RipartizioneMovimenti ripartizione,
        int id,
        MovimentoRichiesta richiesta,
        CancellationToken ct)
    {
        var movimento = await db.Movimenti.Include(x => x.Quote)
            .Where(VisibilitaEntrate.Visibile(utenteCorrente.Id))
            .SingleOrDefaultAsync(x => x.Id == id, ct);
        if (movimento is null)
        {
            return NonTrovato();
        }
        if (await DiBollettaAsync(db, id, ct))
        {
            return CollegatoABolletta("modificarlo");
        }
        if (await DiVoceDareAvereAsync(db, id, utenteCorrente.Id, ct))
        {
            return CollegatoADareAvere("modificarlo");
        }

        var errori = await VerificaRiferimentiAsync(db, richiesta, movimento, utenteCorrente.Id, ct);
        if (errori.Count > 0)
        {
            return TypedResults.ValidationProblem(errori);
        }

        Applica(movimento, richiesta);
        errori = await ripartizione.ApplicaAsync(movimento, richiesta.Ripartizione(), ct);
        if (errori.Count > 0)
        {
            return TypedResults.ValidationProblem(errori);
        }
        await db.SaveChangesAsync(ct);

        // Si valuta solo la situazione nuova (categoria e data dopo la modifica).
        return TypedResults.Ok((await CaricaDtoAsync(db, id, utenteCorrente.Id, ct))! with
        {
            AvvisiSoglia = await avvisiSoglia.CalcolaAsync(movimento.CategoriaId, movimento.Tipo, movimento.Data, ct),
        });
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Elimina(
        CasaDbContext db, IUtenteCorrente utenteCorrente, int id, CancellationToken ct)
    {
        if (await DiBollettaAsync(db, id, ct))
        {
            return CollegatoABolletta("eliminarlo");
        }
        if (await DiVoceDareAvereAsync(db, id, utenteCorrente.Id, ct))
        {
            return CollegatoADareAvere("eliminarlo");
        }

        // Il vincolo FK della bolletta impedisce comunque di eliminare un movimento pagato nel frattempo.
        var eliminati = await db.Movimenti
            .Where(VisibilitaEntrate.Visibile(utenteCorrente.Id))
            .Where(x => x.Id == id)
            .ExecuteDeleteAsync(ct);
        return eliminati == 0 ? NonTrovato() : TypedResults.NoContent();
    }

    /// <summary>Un movimento che paga una bolletta si gestisce solo dalla bolletta (modifica, annullamento pagamento).</summary>
    private static Task<bool> DiBollettaAsync(CasaDbContext db, int id, CancellationToken ct) =>
        db.Bollette.AnyAsync(b => b.MovimentoId == id, ct);

    private static ProblemHttpResult CollegatoABolletta(string azione) =>
        Problemi.Conflitto(
            $"Il movimento è il pagamento di una bolletta: per {azione} modifica la bolletta o annullane il pagamento dalla scheda Bollette.");

    /// <summary>Solo tra i movimenti visibili: un'entrata di altri resta un 404.</summary>
    private static Task<bool> DiVoceDareAvereAsync(CasaDbContext db, int id, int utenteId, CancellationToken ct) =>
        db.Movimenti.Where(VisibilitaEntrate.Visibile(utenteId))
            .AnyAsync(x => x.Id == id && x.VoceDareAvere != null, ct);

    private static ProblemHttpResult CollegatoADareAvere(string azione) =>
        Problemi.Conflitto(
            $"Il movimento è il saldo di una voce dare/avere: per {azione} annulla il saldo dalla sezione Dare/Avere.");

    /// <summary>In modifica si accettano le anagrafiche disattivate già associate al movimento.</summary>
    private static Task<Dictionary<string, string[]>> VerificaRiferimentiAsync(
        CasaDbContext db, MovimentoRichiesta richiesta, Movimento? esistente, int utenteId, CancellationToken ct) =>
        db.VerificaRiferimentiAsync(
            richiesta,
            esistente is null
                ? AnagraficheAssociate.Nessuna
                : new AnagraficheAssociate(
                    esistente.CategoriaId, esistente.ModalitaPagamentoId, esistente.ModalitaDestinazioneId, esistente.FornitoreId),
            ct,
            utenteId);

    /// <summary>Il collegamento a una ricorrenza (se generato) non cambia: si modificano solo i dati.</summary>
    private static void Applica(Movimento movimento, MovimentoRichiesta richiesta)
    {
        movimento.Tipo = richiesta.Tipo;
        movimento.Data = richiesta.Data;
        movimento.Importo = richiesta.Importo;
        movimento.CategoriaId = richiesta.CategoriaId;
        movimento.ModalitaPagamentoId = richiesta.ModalitaPagamentoId;
        movimento.ModalitaDestinazioneId = richiesta.ModalitaDestinazioneId;
        movimento.FornitoreId = richiesta.FornitoreId;
        movimento.Descrizione = VerificheMovimento.PulisciDescrizione(richiesta.Descrizione);
    }

    /// <summary>Rende letterali i caratteri speciali di LIKE (%, _ e il carattere di escape).</summary>
    private static string EscapeLike(string testo) =>
        testo.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    /// <summary>Movimento dell'abitazione corrente (filtro globale) già creato con la chiave del client.</summary>
    private static async Task<MovimentoDto?> GiaRegistratoAsync(CasaDbContext db, Guid? chiaveClient, CancellationToken ct) =>
        chiaveClient is null
            ? null
            : await db.Movimenti.AsNoTracking().Where(x => x.ChiaveClient == chiaveClient).Select(Proiezione).SingleOrDefaultAsync(ct);

    /// <summary>Null se il movimento non esiste o è un'entrata di altri.</summary>
    private static Task<MovimentoDto?> CaricaDtoAsync(CasaDbContext db, int id, int utenteId, CancellationToken ct) =>
        db.Movimenti.AsNoTracking()
            .Where(VisibilitaEntrate.Visibile(utenteId))
            .Where(x => x.Id == id)
            .Select(Proiezione)
            .SingleOrDefaultAsync(ct);

    private static readonly System.Linq.Expressions.Expression<Func<Movimento, MovimentoDto>> Proiezione =
        x => new MovimentoDto(
            x.Id,
            x.Tipo,
            x.Data,
            x.Importo,
            x.CategoriaId,
            x.Categoria == null ? null : x.Categoria.Nome,
            x.ModalitaPagamentoId,
            x.ModalitaPagamento.Nome,
            x.ModalitaDestinazioneId,
            x.ModalitaDestinazione == null ? null : x.ModalitaDestinazione.Nome,
            x.CreatoDaUtenteId,
            x.CreatoDa.NomeVisualizzato ?? x.CreatoDa.Email,
            x.Descrizione,
            x.CreatoIl,
            x.ModificatoIl,
            x.Bolletta == null ? null : x.Bolletta.Id,
            x.MovimentoRicorrenteId,
            x.MovimentoRicorrente == null ? null : x.MovimentoRicorrente.Nome,
            x.PagatoDaUtenteId,
            x.PagatoDa == null ? null : x.PagatoDa.NomeVisualizzato ?? x.PagatoDa.Email,
            x.Divisione,
            x.FornitoreId,
            x.Fornitore == null ? null : x.Fornitore.Nome,
            x.Categoria != null && x.Categoria.ImportoNascosto,
            x.VoceDareAvere != null)
        {
            Quote = x.Quote
                .OrderBy(q => q.UtenteId)
                .Select(q => new QuotaMovimentoDto(q.UtenteId, q.Utente.NomeVisualizzato ?? q.Utente.Email, q.Importo))
                .ToList(),
        };

    private static ProblemHttpResult NonTrovato() => Problemi.NonTrovato("Movimento non trovato");
}
