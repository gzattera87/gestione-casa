using System.Globalization;
using Casa.Api.Abitazioni;
using Casa.Api.Comune;
using Casa.Api.Soglie;
using Casa.Domain;
using Casa.Domain.Contesto;
using Casa.Infrastructure;
using Casa.Infrastructure.Ripartizione;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Bollette;

public sealed record BollettaDto(
    int Id,
    int UtenzaId,
    string UtenzaNome,
    TipoUtenza UtenzaTipo,
    UnitaMisura UnitaMisura,
    string? NumeroDocumento,
    DateOnly? DataEmissione,
    DateOnly PeriodoDal,
    DateOnly PeriodoAl,
    decimal? Consumo,
    decimal Importo,
    DateOnly DataScadenza,
    DateOnly? DataPagamento,
    int? MovimentoId,
    int? ModalitaPagamentoId,
    string? ModalitaPagamentoNome,
    // Importo / consumo con 4 decimali; null senza consumo.
    decimal? CostoUnitario,
    StatoBolletta Stato,
    // Importo negativo: conguaglio a rimborso.
    bool ACredito,
    int CreatoDaUtenteId,
    string CreatoDaNome,
    string? Note,
    // Avvisi non bloccanti (es. periodo sovrapposto): valorizzati nel dettaglio, in creazione e in modifica.
    List<string> Avvisi,
    DateTimeOffset CreatoIl,
    DateTimeOffset ModificatoIl,
    // Ricorrenza che ha generato la bolletta (null se inserita a mano).
    int? MovimentoRicorrenteId = null,
    string? MovimentoRicorrenteNome = null,
    bool Conguaglio = false,
    // Parte dell'importo dovuta al conguaglio; null = l'intera bolletta.
    decimal? QuotaConguaglio = null)
{
    /// <summary>Soglie di spesa raggiunte dal movimento di pagamento: valorizzato solo dal pagamento.</summary>
    public List<AvvisoSogliaDto> AvvisiSoglia { get; init; } = [];
}

/// <summary>Body di creazione e modifica. Il pagamento si registra con POST /{id}/pagamento.</summary>
public sealed record BollettaRichiesta(
    int UtenzaId,
    DateOnly PeriodoDal,
    DateOnly PeriodoAl,
    decimal Importo,
    DateOnly DataScadenza,
    decimal? Consumo = null,
    string? NumeroDocumento = null,
    DateOnly? DataEmissione = null,
    string? Note = null,
    bool Conguaglio = false,
    decimal? QuotaConguaglio = null);

public sealed record PagamentoRichiesta(DateOnly Data, int ModalitaPagamentoId);

public sealed class BollettaRichiestaValidator : AbstractValidator<BollettaRichiesta>
{
    public BollettaRichiestaValidator()
    {
        RuleFor(r => r.UtenzaId).GreaterThan(0).WithMessage("L'utenza è obbligatoria.");
        RuleFor(r => r.PeriodoDal).NotEqual(default(DateOnly)).WithMessage("L'inizio del periodo è obbligatorio.");
        RuleFor(r => r.PeriodoAl)
            .NotEqual(default(DateOnly)).WithMessage("La fine del periodo è obbligatoria.")
            .GreaterThanOrEqualTo(r => r.PeriodoDal).WithMessage("La fine del periodo non può precedere l'inizio.");
        RuleFor(r => r.DataScadenza).NotEqual(default(DateOnly)).WithMessage("La data di scadenza è obbligatoria.");
        RuleFor(r => r.Importo)
            .NotEqual(0).WithMessage("L'importo non può essere zero.")
            .PrecisionScale(12, 2, ignoreTrailingZeros: true)
            .WithMessage("L'importo ha al massimo 10 cifre intere e 2 decimali.");
        // Senza conguaglio la quota si ignora: la azzera il dominio.
        RuleFor(r => r.QuotaConguaglio)
            .NotEqual(0).WithMessage("La quota di conguaglio non può essere zero.")
            .PrecisionScale(12, 2, ignoreTrailingZeros: true)
            .WithMessage("La quota di conguaglio ha al massimo 10 cifre intere e 2 decimali.")
            .When(r => r.QuotaConguaglio is not null && (r.Conguaglio || r.Importo < 0));
        // Si sottrae dal movimento di pagamento: deve restare un importo positivo.
        RuleFor(r => r.QuotaConguaglio)
            .Must((r, quota) => quota < r.Importo)
            .WithMessage("La quota di conguaglio deve essere minore dell'importo.")
            .When(r => r.Conguaglio && r.Importo > 0 && r.QuotaConguaglio > 0);
        RuleFor(r => r.Consumo)
            .GreaterThanOrEqualTo(0).WithMessage("Il consumo non può essere negativo.")
            .PrecisionScale(12, 3, ignoreTrailingZeros: true)
            .WithMessage("Il consumo ha al massimo 9 cifre intere e 3 decimali.")
            .When(r => r.Consumo is not null);
        RuleFor(r => r.NumeroDocumento).MaximumLength(Bolletta.LunghezzaNumeroDocumento);
        RuleFor(r => r.Note).MaximumLength(Bolletta.LunghezzaNote);
    }
}

public sealed class PagamentoRichiestaValidator : AbstractValidator<PagamentoRichiesta>
{
    public PagamentoRichiestaValidator()
    {
        RuleFor(r => r.Data).NotEqual(default(DateOnly)).WithMessage("La data di pagamento è obbligatoria.");
        RuleFor(r => r.ModalitaPagamentoId).GreaterThan(0).WithMessage("La modalità di pagamento è obbligatoria.");
    }
}

public sealed class BolletteEndpoints : IModuloAbitazione
{
    public void Map(RouteGroupBuilder abitazione)
    {
        var bollette = abitazione.MapGroup("/bollette").WithTags("Bollette");

        bollette.MapGet("/", Elenco).WithName("GetBollette");
        bollette.MapGet("/{id:int}", Dettaglio).WithName("GetBolletta");
        bollette.MapPost("/", Crea).Valida<BollettaRichiesta>();
        bollette.MapPut("/{id:int}", Modifica).Valida<BollettaRichiesta>();
        bollette.MapDelete("/{id:int}", Elimina);
        bollette.MapPost("/{id:int}/pagamento", Paga).Valida<PagamentoRichiesta>();
        bollette.MapDelete("/{id:int}/pagamento", AnnullaPagamento);
    }

    /// <summary>
    /// Bollette scadute e in scadenza in cima (dalla più urgente), poi le altre per scadenza decrescente.
    /// <c>anno</c> seleziona le bollette il cui periodo di competenza tocca quell'anno.
    /// </summary>
    private static async Task<Ok<List<BollettaDto>>> Elenco(
        CasaDbContext db,
        TimeProvider timeProvider,
        int? utenzaId,
        int? anno,
        StatoBolletta? stato,
        CancellationToken ct)
    {
        var oggi = Oggi(timeProvider);
        var limiteScadenza = oggi.AddDays(Bolletta.GiorniPreavvisoScadenza);
        var query = db.Bollette.AsNoTracking();

        if (utenzaId is not null)
        {
            query = query.Where(b => b.UtenzaId == utenzaId);
        }
        if (anno is >= 1 and <= 9999)
        {
            var inizio = new DateOnly(anno.Value, 1, 1);
            var fine = new DateOnly(anno.Value, 12, 31);
            query = query.Where(b => b.PeriodoDal <= fine && b.PeriodoAl >= inizio);
        }
        query = stato switch
        {
            StatoBolletta.Pagata => query.Where(b => b.DataPagamento != null),
            StatoBolletta.Scaduta => query.Where(b => b.DataPagamento == null && b.DataScadenza < oggi),
            StatoBolletta.InScadenza => query.Where(b => b.DataPagamento == null && b.DataScadenza >= oggi && b.DataScadenza <= limiteScadenza),
            StatoBolletta.DaPagare => query.Where(b => b.DataPagamento == null && b.DataScadenza > limiteScadenza),
            _ => query,
        };

        var righe = await query.Select(ProiezioneRiga).ToListAsync(ct);

        var elenco = righe
            .Select(r => ToDto(r, oggi, []))
            .OrderBy(d => d.Stato is StatoBolletta.Scaduta or StatoBolletta.InScadenza ? 0 : 1)
            .ThenBy(d => d.Stato is StatoBolletta.Scaduta or StatoBolletta.InScadenza ? d.DataScadenza.DayNumber : -d.DataScadenza.DayNumber)
            .ThenByDescending(d => d.Id)
            .ToList();
        return TypedResults.Ok(elenco);
    }

    private static async Task<Results<Ok<BollettaDto>, ProblemHttpResult>> Dettaglio(
        CasaDbContext db, TimeProvider timeProvider, int id, CancellationToken ct)
    {
        var dto = await CaricaDtoAsync(db, timeProvider, id, ct);
        return dto is null ? NonTrovata() : TypedResults.Ok(dto);
    }

    private static async Task<Results<Created<BollettaDto>, ValidationProblem>> Crea(
        CasaDbContext db,
        TimeProvider timeProvider,
        IUtenteCorrente utenteCorrente,
        int abitazioneId,
        BollettaRichiesta richiesta,
        CancellationToken ct)
    {
        if (await VerificaUtenzaAsync(db, richiesta.UtenzaId, giaAssociata: null, ct) is { } errore)
        {
            return errore;
        }

        var bolletta = new Bolletta { CreatoDaUtenteId = utenteCorrente.Id };
        Applica(bolletta, richiesta);
        db.Bollette.Add(bolletta);
        await db.SaveChangesAsync(ct);

        var dto = (await CaricaDtoAsync(db, timeProvider, bolletta.Id, ct))!;
        return TypedResults.Created($"/api/v1/abitazioni/{abitazioneId}/bollette/{bolletta.Id}", dto);
    }

    /// <summary>
    /// Se la bolletta è pagata, il movimento collegato segue importo, verso e descrizione; le quote si
    /// ricalcolano conservando il pagatore già fissato.
    /// </summary>
    private static async Task<Results<Ok<BollettaDto>, ProblemHttpResult, ValidationProblem>> Modifica(
        CasaDbContext db,
        TimeProvider timeProvider,
        RipartizioneMovimenti ripartizione,
        int id,
        BollettaRichiesta richiesta,
        CancellationToken ct)
    {
        var bolletta = await db.Bollette
            .Include(b => b.Movimento)
            .ThenInclude(m => m!.Quote)
            .SingleOrDefaultAsync(b => b.Id == id, ct);
        if (bolletta is null)
        {
            return NonTrovata();
        }

        if (await VerificaUtenzaAsync(db, richiesta.UtenzaId, bolletta.UtenzaId, ct) is { } errore)
        {
            return errore;
        }

        Applica(bolletta, richiesta);

        if (bolletta.Movimento is { } movimento)
        {
            var categoriaId = await CategoriaDiSistemaAsync(db, bolletta.TipoMovimentoPagamento, ct);
            if (categoriaId is null)
            {
                return CategoriaDiSistemaMancante();
            }

            var utenza = await db.Utenze.Where(u => u.Id == bolletta.UtenzaId)
                .Select(u => new { u.Nome, u.FornitoreId })
                .SingleAsync(ct);
            var datiRipartizione = movimento.Divisione is null
                ? DatiRipartizione.Proposta
                : new DatiRipartizione(new PagatoDaRichiesta(movimento.PagatoDaUtenteId));
            bolletta.AllineaMovimento(movimento, utenza.Nome, categoriaId.Value, utenza.FornitoreId);
            var errori = await ripartizione.ApplicaAsync(movimento, datiRipartizione, ct);
            if (errori.Count > 0)
            {
                return TypedResults.ValidationProblem(errori);
            }
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.Ok((await CaricaDtoAsync(db, timeProvider, id, ct))!);
    }

    /// <summary>Elimina la bolletta e, se pagata, il movimento collegato.</summary>
    private static async Task<Results<NoContent, ProblemHttpResult>> Elimina(CasaDbContext db, int id, CancellationToken ct)
    {
        var bolletta = await db.Bollette
            .Include(b => b.Movimento)
            .SingleOrDefaultAsync(b => b.Id == id, ct);
        if (bolletta is null)
        {
            return NonTrovata();
        }

        await using var transazione = await db.Database.BeginTransactionAsync(ct);
        var movimento = bolletta.Movimento;
        db.Bollette.Remove(bolletta);
        await db.SaveChangesAsync(ct);
        if (movimento is not null)
        {
            db.Movimenti.Remove(movimento);
            await db.SaveChangesAsync(ct);
        }
        await transazione.CommitAsync(ct);

        return TypedResults.NoContent();
    }

    /// <summary>
    /// Segna la bolletta come pagata e crea nella stessa transazione il movimento collegato:
    /// uscita su "Utenze" o, per un conguaglio a credito, entrata su "Rimborsi utenze",
    /// con <see cref="Bolletta.ImportoMovimento"/>.
    /// </summary>
    private static async Task<Results<Ok<BollettaDto>, ProblemHttpResult, ValidationProblem>> Paga(
        CasaDbContext db,
        TimeProvider timeProvider,
        IUtenteCorrente utenteCorrente,
        IAvvisiSoglia avvisiSoglia,
        RipartizioneMovimenti ripartizione,
        int id,
        PagamentoRichiesta richiesta,
        CancellationToken ct)
    {
        var bolletta = await db.Bollette
            .Include(b => b.Utenza)
            .SingleOrDefaultAsync(b => b.Id == id, ct);
        if (bolletta is null)
        {
            return NonTrovata();
        }
        if (bolletta.DataPagamento is not null)
        {
            return Problemi.Conflitto("La bolletta è già pagata: annullare prima il pagamento.");
        }

        var modalitaAttiva = await db.ModalitaPagamento.AsNoTracking()
            .Where(m => m.Id == richiesta.ModalitaPagamentoId)
            .Select(m => (bool?)m.Attiva)
            .SingleOrDefaultAsync(ct);
        if (modalitaAttiva is null)
        {
            return Problemi.NonValido("modalitaPagamentoId", "La modalità di pagamento non esiste in questa abitazione.");
        }
        if (modalitaAttiva == false)
        {
            return Problemi.NonValido("modalitaPagamentoId", "La modalità di pagamento è disattivata.");
        }

        var categoriaId = await CategoriaDiSistemaAsync(db, bolletta.TipoMovimentoPagamento, ct);
        if (categoriaId is null)
        {
            return CategoriaDiSistemaMancante();
        }

        var movimento = new Movimento
        {
            Data = richiesta.Data,
            ModalitaPagamentoId = richiesta.ModalitaPagamentoId,
            CreatoDaUtenteId = utenteCorrente.Id,
        };
        bolletta.AllineaMovimento(movimento, bolletta.Utenza.Nome, categoriaId.Value, bolletta.Utenza.FornitoreId);

        // Pagatore proposto dalla modalità scelta, divisione secondo le quote.
        var errori = await ripartizione.ApplicaAsync(movimento, DatiRipartizione.Proposta, ct);
        if (errori.Count > 0)
        {
            return TypedResults.ValidationProblem(errori);
        }

        await using (var transazione = await db.Database.BeginTransactionAsync(ct))
        {
            db.Movimenti.Add(movimento);
            await db.SaveChangesAsync(ct);

            bolletta.MovimentoId = movimento.Id;
            bolletta.DataPagamento = richiesta.Data;
            await db.SaveChangesAsync(ct);
            await transazione.CommitAsync(ct);
        }

        return TypedResults.Ok((await CaricaDtoAsync(db, timeProvider, id, ct))! with
        {
            AvvisiSoglia = await avvisiSoglia.CalcolaAsync(movimento.CategoriaId, movimento.Tipo, movimento.Data, ct),
        });
    }

    /// <summary>Annulla il pagamento eliminando il movimento collegato: la bolletta torna da pagare.</summary>
    private static async Task<Results<Ok<BollettaDto>, ProblemHttpResult>> AnnullaPagamento(
        CasaDbContext db, TimeProvider timeProvider, int id, CancellationToken ct)
    {
        var bolletta = await db.Bollette
            .Include(b => b.Movimento)
            .SingleOrDefaultAsync(b => b.Id == id, ct);
        if (bolletta is null)
        {
            return NonTrovata();
        }
        if (bolletta.Movimento is not { } movimento)
        {
            return Problemi.Conflitto("La bolletta non è pagata.");
        }

        await using (var transazione = await db.Database.BeginTransactionAsync(ct))
        {
            bolletta.Movimento = null;
            bolletta.MovimentoId = null;
            bolletta.DataPagamento = null;
            await db.SaveChangesAsync(ct);

            db.Movimenti.Remove(movimento);
            await db.SaveChangesAsync(ct);
            await transazione.CommitAsync(ct);
        }

        return TypedResults.Ok((await CaricaDtoAsync(db, timeProvider, id, ct))!);
    }

    /// <summary>
    /// L'utenza deve esistere nell'abitazione corrente (il filtro globale esclude le altre) ed essere attiva,
    /// salvo che sia quella già associata alla bolletta.
    /// </summary>
    private static async Task<ValidationProblem?> VerificaUtenzaAsync(
        CasaDbContext db, int utenzaId, int? giaAssociata, CancellationToken ct)
    {
        var attiva = await db.Utenze.AsNoTracking()
            .Where(u => u.Id == utenzaId)
            .Select(u => (bool?)u.Attiva)
            .SingleOrDefaultAsync(ct);
        if (attiva is null)
        {
            return Problemi.NonValido("utenzaId", "L'utenza non esiste in questa abitazione.");
        }
        if (attiva == false && utenzaId != giaAssociata)
        {
            return Problemi.NonValido("utenzaId", "L'utenza è disattivata.");
        }
        return null;
    }

    private static void Applica(Bolletta bolletta, BollettaRichiesta richiesta)
    {
        bolletta.UtenzaId = richiesta.UtenzaId;
        bolletta.NumeroDocumento = Pulisci(richiesta.NumeroDocumento);
        bolletta.DataEmissione = richiesta.DataEmissione;
        bolletta.PeriodoDal = richiesta.PeriodoDal;
        bolletta.PeriodoAl = richiesta.PeriodoAl;
        bolletta.Consumo = richiesta.Consumo;
        bolletta.Importo = richiesta.Importo;
        bolletta.ImpostaConguaglio(richiesta.Conguaglio, richiesta.QuotaConguaglio);
        bolletta.DataScadenza = richiesta.DataScadenza;
        bolletta.Note = Pulisci(richiesta.Note);
    }

    /// <summary>
    /// Categoria di sistema del verso ("Utenze" per le uscite, "Rimborsi utenze" per le entrate),
    /// cercata per flag e tipo: resta valida anche se l'utente la rinomina.
    /// </summary>
    private static Task<int?> CategoriaDiSistemaAsync(CasaDbContext db, TipoMovimento tipo, CancellationToken ct) =>
        db.Categorie.AsNoTracking()
            .Where(c => c.DiSistema && c.Tipo == tipo)
            .OrderBy(c => c.Id)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync(ct);

    private static string? Pulisci(string? testo) => string.IsNullOrWhiteSpace(testo) ? null : testo.Trim();

    private static DateOnly Oggi(TimeProvider timeProvider) =>
        DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

    private static async Task<BollettaDto?> CaricaDtoAsync(
        CasaDbContext db, TimeProvider timeProvider, int id, CancellationToken ct)
    {
        var riga = await db.Bollette.AsNoTracking().Where(b => b.Id == id).Select(ProiezioneRiga).SingleOrDefaultAsync(ct);
        if (riga is null)
        {
            return null;
        }

        var sovrapposte = await db.Bollette.AsNoTracking()
            .Where(b => b.UtenzaId == riga.UtenzaId
                && b.Id != riga.Id
                && b.PeriodoDal <= riga.PeriodoAl
                && b.PeriodoAl >= riga.PeriodoDal)
            .OrderBy(b => b.PeriodoDal)
            .Select(b => new { b.PeriodoDal, b.PeriodoAl })
            .ToListAsync(ct);

        var avvisi = sovrapposte
            .Select(b => string.Create(
                CultureInfo.InvariantCulture,
                $"Il periodo si sovrappone a quello di un'altra bolletta della stessa utenza ({b.PeriodoDal:dd/MM/yyyy}–{b.PeriodoAl:dd/MM/yyyy})."))
            .ToList();

        return ToDto(riga, Oggi(timeProvider), avvisi);
    }

    private sealed record Riga(
        int Id,
        int UtenzaId,
        string UtenzaNome,
        TipoUtenza UtenzaTipo,
        UnitaMisura UnitaMisura,
        string? NumeroDocumento,
        DateOnly? DataEmissione,
        DateOnly PeriodoDal,
        DateOnly PeriodoAl,
        decimal? Consumo,
        decimal Importo,
        DateOnly DataScadenza,
        DateOnly? DataPagamento,
        int? MovimentoId,
        int? ModalitaPagamentoId,
        string? ModalitaPagamentoNome,
        int CreatoDaUtenteId,
        string CreatoDaNome,
        string? Note,
        DateTimeOffset CreatoIl,
        DateTimeOffset ModificatoIl,
        int? MovimentoRicorrenteId,
        string? MovimentoRicorrenteNome,
        bool Conguaglio,
        decimal? QuotaConguaglio);

    private static readonly System.Linq.Expressions.Expression<Func<Bolletta, Riga>> ProiezioneRiga =
        b => new Riga(
            b.Id,
            b.UtenzaId,
            b.Utenza.Nome,
            b.Utenza.Tipo,
            b.Utenza.UnitaMisura,
            b.NumeroDocumento,
            b.DataEmissione,
            b.PeriodoDal,
            b.PeriodoAl,
            b.Consumo,
            b.Importo,
            b.DataScadenza,
            b.DataPagamento,
            b.MovimentoId,
            b.Movimento == null ? null : b.Movimento.ModalitaPagamentoId,
            b.Movimento == null ? null : b.Movimento.ModalitaPagamento.Nome,
            b.CreatoDaUtenteId,
            b.CreatoDa.NomeVisualizzato ?? b.CreatoDa.Email,
            b.Note,
            b.CreatoIl,
            b.ModificatoIl,
            b.MovimentoRicorrenteId,
            b.MovimentoRicorrente == null ? null : b.MovimentoRicorrente.Nome,
            b.Conguaglio,
            b.QuotaConguaglio);

    private static BollettaDto ToDto(Riga r, DateOnly oggi, List<string> avvisi) => new(
        r.Id,
        r.UtenzaId,
        r.UtenzaNome,
        r.UtenzaTipo,
        r.UnitaMisura,
        r.NumeroDocumento,
        r.DataEmissione,
        r.PeriodoDal,
        r.PeriodoAl,
        r.Consumo,
        r.Importo,
        r.DataScadenza,
        r.DataPagamento,
        r.MovimentoId,
        r.ModalitaPagamentoId,
        r.ModalitaPagamentoNome,
        Bolletta.CalcolaCostoUnitario(r.Importo, r.Consumo),
        Bolletta.CalcolaStato(r.DataScadenza, r.DataPagamento, oggi),
        r.Importo < 0,
        r.CreatoDaUtenteId,
        r.CreatoDaNome,
        r.Note,
        avvisi,
        r.CreatoIl,
        r.ModificatoIl,
        r.MovimentoRicorrenteId,
        r.MovimentoRicorrenteNome,
        r.Conguaglio,
        r.QuotaConguaglio);

    private static ProblemHttpResult NonTrovata() => Problemi.NonTrovato("Bolletta non trovata");

    private static ProblemHttpResult CategoriaDiSistemaMancante() =>
        Problemi.Conflitto("Manca la categoria di sistema per i movimenti delle bollette.");
}
