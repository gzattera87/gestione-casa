using Casa.Api.Abitazioni;
using Casa.Api.Comune;
using Casa.Api.Movimenti;
using Casa.Domain;
using Casa.Domain.Contesto;
using Casa.Infrastructure;
using Casa.Infrastructure.Ricorrenze;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Ricorrenze;

public sealed record RicorrenzaDto(
    int Id,
    string Nome,
    TipoMovimento Tipo,
    decimal Importo,
    int? CategoriaId,
    string? CategoriaNome,
    int ModalitaPagamentoId,
    string ModalitaNome,
    int? ModalitaDestinazioneId,
    string? ModalitaDestinazioneNome,
    string? Descrizione,
    FrequenzaRicorrenza Frequenza,
    int Intervallo,
    DateOnly DataInizio,
    DateOnly? DataFine,
    int? NumeroOccorrenze,
    bool Attiva,
    bool Conclusa,
    DateOnly? ProssimaData,
    List<DateOnly> ProssimeDate,
    int OccorrenzeGenerate,
    int Arretrati,
    int? FornitoreId,
    string? FornitoreNome,
    int? UtenzaId,
    string? UtenzaNome);

/// <summary>
/// Body di creazione e modifica. Per il giroconto <c>ModalitaPagamentoId</c> è l'origine.
/// <c>DataFine</c> e <c>NumeroOccorrenze</c> sono alternative (nessuna = senza fine).
/// </summary>
public sealed record RicorrenzaRichiesta(
    string Nome,
    TipoMovimento Tipo,
    decimal Importo,
    int? CategoriaId,
    int ModalitaPagamentoId,
    FrequenzaRicorrenza Frequenza,
    int Intervallo,
    DateOnly DataInizio,
    int? ModalitaDestinazioneId = null,
    string? Descrizione = null,
    DateOnly? DataFine = null,
    int? NumeroOccorrenze = null,
    int? FornitoreId = null,
    int? UtenzaId = null) : IDatiMovimento;

public sealed class RicorrenzaRichiestaValidator : AbstractValidator<RicorrenzaRichiesta>
{
    public RicorrenzaRichiestaValidator()
    {
        RuleFor(r => r.Nome)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Il nome è obbligatorio.")
            .MaximumLength(MovimentoRicorrente.LunghezzaNome);
        Include(new DatiMovimentoValidator());

        RuleFor(r => r.Frequenza).IsInEnum();
        RuleFor(r => r.Intervallo)
            .InclusiveBetween(1, MovimentoRicorrente.IntervalloMassimo)
            .WithMessage($"L'intervallo va da 1 a {MovimentoRicorrente.IntervalloMassimo}.");
        RuleFor(r => r.DataInizio).NotEqual(default(DateOnly)).WithMessage("La data di inizio è obbligatoria.");
        RuleFor(r => r.DataFine)
            .GreaterThanOrEqualTo(r => r.DataInizio).WithMessage("La data di fine non può precedere la data di inizio.")
            .When(r => r.DataFine is not null);
        RuleFor(r => r.NumeroOccorrenze)
            .InclusiveBetween(1, MovimentoRicorrente.OccorrenzeMassime)
            .WithMessage($"Il numero di occorrenze va da 1 a {MovimentoRicorrente.OccorrenzeMassime}.")
            .When(r => r.NumeroOccorrenze is not null);
        RuleFor(r => r.NumeroOccorrenze)
            .Null().WithMessage("Indica la data di fine oppure il numero di occorrenze, non entrambi.")
            .When(r => r.DataFine is not null);

        // Collegata a un'utenza: solo uscite; categoria e fornitore li dà l'utenza e non si indicano.
        When(r => r.UtenzaId is not null, () =>
        {
            RuleFor(r => r.UtenzaId)
                .Must((r, _) => r.Tipo == TipoMovimento.Uscita)
                .WithMessage("Solo una ricorrenza di uscita può essere collegata a un'utenza.");
            RuleFor(r => r.CategoriaId)
                .Null()
                .When(r => r.Tipo == TipoMovimento.Uscita)
                .WithMessage("Una ricorrenza collegata a un'utenza non ha categoria: le bollette usano la categoria \"Utenze\".");
            RuleFor(r => r.FornitoreId)
                .Null()
                .When(r => r.Tipo == TipoMovimento.Uscita)
                .WithMessage("Una ricorrenza collegata a un'utenza non ha fornitore: le bollette usano quello dell'utenza.");
        });
    }
}

/// <summary>Alla riattivazione: registrare le occorrenze arretrate o ripartire da oggi saltandole.</summary>
public enum ArretratiRiattivazione
{
    Registra = 1,
    Salta = 2,
}

public sealed record RiattivazioneRichiesta(ArretratiRiattivazione Arretrati);

public sealed class RiattivazioneRichiestaValidator : AbstractValidator<RiattivazioneRichiesta>
{
    public RiattivazioneRichiestaValidator() =>
        RuleFor(r => r.Arretrati).IsInEnum().WithMessage("Indica se registrare gli arretrati (Registra) o saltarli (Salta).");
}

/// <summary><c>Creati</c> = movimenti semplici, <c>BolletteCreate</c> = bollette (anche se pagate in automatico).</summary>
public sealed record EsecuzioneRicorrenzaDto(int Id, string Nome, int Creati, List<string> Avvisi, int BolletteCreate);

/// <summary>Esito della generazione: movimenti e bollette registrati e avvisi per ricorrenza.</summary>
public sealed record EsecuzioneDto(int MovimentiCreati, int BolletteCreate, List<EsecuzioneRicorrenzaDto> Ricorrenze);

public sealed class RicorrenzeEndpoints : IModuloAbitazione
{
    private const int DatePreviste = 3;

    public void Map(RouteGroupBuilder abitazione)
    {
        var ricorrenze = abitazione.MapGroup("/ricorrenze").WithTags("Ricorrenze");

        ricorrenze.MapGet("/", Elenco).WithName("GetRicorrenze");
        ricorrenze.MapGet("/{id:int}", Dettaglio).WithName("GetRicorrenza");
        ricorrenze.MapPost("/", Crea).Valida<RicorrenzaRichiesta>();
        ricorrenze.MapPut("/{id:int}", Modifica).Valida<RicorrenzaRichiesta>();
        ricorrenze.MapDelete("/{id:int}", Elimina);
        ricorrenze.MapPost("/{id:int}/salta", Salta);
        ricorrenze.MapPost("/{id:int}/sospendi", Sospendi);
        ricorrenze.MapPost("/{id:int}/riattiva", Riattiva).Valida<RiattivazioneRichiesta>();
        ricorrenze.MapPost("/esegui", Esegui);
    }

    private static async Task<Ok<List<RicorrenzaDto>>> Elenco(
        CasaDbContext db, TimeProvider timeProvider, bool? includiInattive, CancellationToken ct)
    {
        var query = ConAnagrafiche(db.MovimentiRicorrenti.AsNoTracking());
        if (includiInattive != true)
        {
            query = query.Where(r => r.Attiva);
        }

        var oggi = Calendario.OggiItalia(timeProvider);
        var elenco = (await query.ToListAsync(ct))
            .OrderByDescending(r => r.Attiva)
            .ThenBy(r => r.Conclusa)
            .ThenBy(r => r.ProssimaData)
            .ThenBy(r => r.Nome, StringComparer.CurrentCultureIgnoreCase)
            .Select(r => ToDto(r, oggi))
            .ToList();
        return TypedResults.Ok(elenco);
    }

    private static async Task<Results<Ok<RicorrenzaDto>, ProblemHttpResult>> Dettaglio(
        CasaDbContext db, TimeProvider timeProvider, int id, CancellationToken ct)
    {
        var dto = await CaricaDtoAsync(db, timeProvider, id, ct);
        return dto is null ? NonTrovata() : TypedResults.Ok(dto);
    }

    private static async Task<Results<Created<RicorrenzaDto>, ProblemHttpResult, ValidationProblem>> Crea(
        CasaDbContext db,
        IUtenteCorrente utenteCorrente,
        TimeProvider timeProvider,
        int abitazioneId,
        RicorrenzaRichiesta richiesta,
        CancellationToken ct)
    {
        var errori = await db.VerificaRiferimentiAsync(richiesta, AnagraficheAssociate.Nessuna, ct);
        await VerificaUtenzaAsync(db, richiesta.UtenzaId, giaCollegata: null, errori, ct);
        if (errori.Count > 0)
        {
            return TypedResults.ValidationProblem(errori);
        }

        var nome = richiesta.Nome.Trim();
        if (await NomeEsistenteAsync(db, nome, escludiId: null, ct))
        {
            return NomeDuplicato(nome);
        }

        var ricorrenza = new MovimentoRicorrente { Nome = nome, CreatoDaUtenteId = utenteCorrente.Id };
        Applica(ricorrenza, richiesta);
        ricorrenza.RipartiDaInizio();
        db.MovimentiRicorrenti.Add(ricorrenza);

        if (!await SalvaAsync(db, ct))
        {
            return NomeDuplicato(nome);
        }

        var dto = (await CaricaDtoAsync(db, timeProvider, ricorrenza.Id, ct))!;
        return TypedResults.Created($"/api/v1/abitazioni/{abitazioneId}/ricorrenze/{ricorrenza.Id}", dto);
    }

    /// <summary>
    /// Vale solo per le occorrenze non ancora registrate. Se cambia la regola (inizio, frequenza o
    /// intervallo) si riparte dalla nuova data di inizio, che deve seguire l'ultima occorrenza registrata.
    /// </summary>
    private static async Task<Results<Ok<RicorrenzaDto>, ProblemHttpResult, ValidationProblem>> Modifica(
        CasaDbContext db, TimeProvider timeProvider, int id, RicorrenzaRichiesta richiesta, CancellationToken ct)
    {
        var ricorrenza = await db.MovimentiRicorrenti.SingleOrDefaultAsync(r => r.Id == id, ct);
        if (ricorrenza is null)
        {
            return NonTrovata();
        }

        var associate = new AnagraficheAssociate(
            ricorrenza.CategoriaId, ricorrenza.ModalitaPagamentoId, ricorrenza.ModalitaDestinazioneId, ricorrenza.FornitoreId);
        var errori = await db.VerificaRiferimentiAsync(richiesta, associate, ct);
        await VerificaUtenzaAsync(db, richiesta.UtenzaId, ricorrenza.UtenzaId, errori, ct);
        if (errori.Count > 0)
        {
            return TypedResults.ValidationProblem(errori);
        }

        var nome = richiesta.Nome.Trim();
        if (await NomeEsistenteAsync(db, nome, escludiId: id, ct))
        {
            return NomeDuplicato(nome);
        }

        var regolaCambiata = ricorrenza.DataInizio != richiesta.DataInizio
            || ricorrenza.Frequenza != richiesta.Frequenza
            || ricorrenza.Intervallo != richiesta.Intervallo;
        if (regolaCambiata)
        {
            var ultimoMovimento = await db.Movimenti
                .Where(m => m.MovimentoRicorrenteId == id)
                .MaxAsync(m => m.DataOccorrenza, ct);
            var ultimaBolletta = await db.Bollette
                .Where(b => b.MovimentoRicorrenteId == id)
                .MaxAsync(b => b.DataOccorrenza, ct);
            var ultima = new[] { ultimoMovimento, ultimaBolletta }.Max();
            if (ultima is { } u && richiesta.DataInizio <= u)
            {
                return Problemi.NonValido(
                    "dataInizio",
                    $"Le occorrenze fino al {u:dd/MM/yyyy} sono già registrate: la nuova data di inizio deve essere successiva.");
            }
        }

        ricorrenza.Nome = nome;
        Applica(ricorrenza, richiesta);
        if (regolaCambiata)
        {
            ricorrenza.RipartiDaInizio();
        }
        else
        {
            ricorrenza.AggiornaProssima();
        }

        if (!await SalvaAsync(db, ct))
        {
            return NomeDuplicato(nome);
        }

        return TypedResults.Ok((await CaricaDtoAsync(db, timeProvider, id, ct))!);
    }

    /// <summary>
    /// Cancella la ricorrenza se non ha generato movimenti né bollette, altrimenti la disattiva:
    /// quanto generato resta.
    /// </summary>
    private static async Task<Results<NoContent, Ok<RicorrenzaDto>, ProblemHttpResult>> Elimina(
        CasaDbContext db, TimeProvider timeProvider, int id, CancellationToken ct)
    {
        var ricorrenza = await db.MovimentiRicorrenti.SingleOrDefaultAsync(r => r.Id == id, ct);
        if (ricorrenza is null)
        {
            return NonTrovata();
        }

        if (await db.Movimenti.AnyAsync(m => m.MovimentoRicorrenteId == id, ct)
            || await db.Bollette.AnyAsync(b => b.MovimentoRicorrenteId == id, ct))
        {
            ricorrenza.Attiva = false;
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok((await CaricaDtoAsync(db, timeProvider, id, ct))!);
        }

        db.MovimentiRicorrenti.Remove(ricorrenza);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    /// <summary>Avanza alla occorrenza successiva senza registrare nulla (non conta per il numero di occorrenze).</summary>
    private static async Task<Results<Ok<RicorrenzaDto>, ProblemHttpResult>> Salta(
        CasaDbContext db, TimeProvider timeProvider, int id, CancellationToken ct)
    {
        var ricorrenza = await db.MovimentiRicorrenti.SingleOrDefaultAsync(r => r.Id == id, ct);
        if (ricorrenza is null)
        {
            return NonTrovata();
        }
        if (ricorrenza.Conclusa)
        {
            return Problemi.Conflitto("La ricorrenza è conclusa: non ci sono occorrenze da saltare.");
        }

        ricorrenza.Salta();
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok((await CaricaDtoAsync(db, timeProvider, id, ct))!);
    }

    private static async Task<Results<Ok<RicorrenzaDto>, ProblemHttpResult>> Sospendi(
        CasaDbContext db, TimeProvider timeProvider, int id, CancellationToken ct)
    {
        var ricorrenza = await db.MovimentiRicorrenti.SingleOrDefaultAsync(r => r.Id == id, ct);
        if (ricorrenza is null)
        {
            return NonTrovata();
        }

        ricorrenza.Attiva = false;
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok((await CaricaDtoAsync(db, timeProvider, id, ct))!);
    }

    /// <summary>
    /// Riattiva la ricorrenza. Le occorrenze arretrate si registrano subito (<c>Registra</c>)
    /// oppure si saltano fino alla prima data da oggi in poi (<c>Salta</c>).
    /// </summary>
    private static async Task<Results<Ok<RicorrenzaDto>, ProblemHttpResult>> Riattiva(
        CasaDbContext db,
        IGeneratoreRicorrenze generatore,
        TimeProvider timeProvider,
        int abitazioneId,
        int id,
        RiattivazioneRichiesta richiesta,
        CancellationToken ct)
    {
        var ricorrenza = await db.MovimentiRicorrenti.SingleOrDefaultAsync(r => r.Id == id, ct);
        if (ricorrenza is null)
        {
            return NonTrovata();
        }

        var oggi = Calendario.OggiItalia(timeProvider);
        if (richiesta.Arretrati == ArretratiRiattivazione.Salta)
        {
            ricorrenza.SaltaFinoA(oggi);
        }
        ricorrenza.Attiva = true;
        await db.SaveChangesAsync(ct);

        if (richiesta.Arretrati == ArretratiRiattivazione.Registra)
        {
            db.ChangeTracker.Clear();
            await generatore.GeneraAsync(abitazioneId, oggi, id, ct);
        }

        return TypedResults.Ok((await CaricaDtoAsync(db, timeProvider, id, ct))!);
    }

    /// <summary>Registra i movimenti dovuti fino a oggi (Europe/Rome) delle ricorrenze dell'abitazione.</summary>
    private static async Task<Ok<EsecuzioneDto>> Esegui(
        IGeneratoreRicorrenze generatore, TimeProvider timeProvider, int abitazioneId, CancellationToken ct)
    {
        var esito = await generatore.GeneraAsync(abitazioneId, Calendario.OggiItalia(timeProvider), ricorrenzaId: null, ct);
        return TypedResults.Ok(new EsecuzioneDto(
            esito.MovimentiCreati,
            esito.BolletteCreate,
            esito.Ricorrenze.Select(r => new EsecuzioneRicorrenzaDto(r.Id, r.Nome, r.Creati, r.Avvisi, r.BolletteCreate)).ToList()));
    }

    private static void Applica(MovimentoRicorrente ricorrenza, RicorrenzaRichiesta richiesta)
    {
        ricorrenza.Tipo = richiesta.Tipo;
        ricorrenza.Importo = richiesta.Importo;
        ricorrenza.CategoriaId = richiesta.CategoriaId;
        ricorrenza.ModalitaPagamentoId = richiesta.ModalitaPagamentoId;
        ricorrenza.ModalitaDestinazioneId = richiesta.ModalitaDestinazioneId;
        ricorrenza.FornitoreId = richiesta.FornitoreId;
        ricorrenza.UtenzaId = richiesta.UtenzaId;
        ricorrenza.Descrizione = VerificheMovimento.PulisciDescrizione(richiesta.Descrizione);
        ricorrenza.Frequenza = richiesta.Frequenza;
        ricorrenza.Intervallo = (short)richiesta.Intervallo;
        ricorrenza.DataInizio = richiesta.DataInizio;
        ricorrenza.DataFine = richiesta.DataFine;
        ricorrenza.NumeroOccorrenze = (short?)richiesta.NumeroOccorrenze;
    }

    /// <summary>
    /// L'utenza collegata deve esistere nell'abitazione corrente (il filtro globale esclude le altre) ed essere
    /// attiva, salvo che sia quella già collegata.
    /// </summary>
    private static async Task VerificaUtenzaAsync(
        CasaDbContext db, int? utenzaId, int? giaCollegata, Dictionary<string, string[]> errori, CancellationToken ct)
    {
        if (utenzaId is null)
        {
            return;
        }

        var attiva = await db.Utenze.AsNoTracking()
            .Where(u => u.Id == utenzaId)
            .Select(u => (bool?)u.Attiva)
            .SingleOrDefaultAsync(ct);
        if (attiva is null)
        {
            errori["utenzaId"] = ["L'utenza non esiste in questa abitazione."];
        }
        else if (attiva == false && utenzaId != giaCollegata)
        {
            errori["utenzaId"] = ["L'utenza è disattivata."];
        }
    }

    private static Task<bool> NomeEsistenteAsync(CasaDbContext db, string nome, int? escludiId, CancellationToken ct)
    {
        var nomeMinuscolo = nome.ToLower();
        return db.MovimentiRicorrenti.AnyAsync(r => r.Nome.ToLower() == nomeMinuscolo && r.Id != escludiId, ct);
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

    private static IQueryable<MovimentoRicorrente> ConAnagrafiche(IQueryable<MovimentoRicorrente> query) =>
        query
            .Include(r => r.Categoria)
            .Include(r => r.ModalitaPagamento)
            .Include(r => r.ModalitaDestinazione)
            .Include(r => r.Fornitore)
            .Include(r => r.Utenza);

    private static async Task<RicorrenzaDto?> CaricaDtoAsync(
        CasaDbContext db, TimeProvider timeProvider, int id, CancellationToken ct)
    {
        var ricorrenza = await ConAnagrafiche(db.MovimentiRicorrenti.AsNoTracking())
            .SingleOrDefaultAsync(r => r.Id == id, ct);
        return ricorrenza is null ? null : ToDto(ricorrenza, Calendario.OggiItalia(timeProvider));
    }

    /// <summary>Prossime date e arretrati sono calcolati: gli arretrati contano anche per una ricorrenza sospesa.</summary>
    private static RicorrenzaDto ToDto(MovimentoRicorrente r, DateOnly oggi) => new(
        r.Id,
        r.Nome,
        r.Tipo,
        r.Importo,
        r.CategoriaId,
        r.Categoria?.Nome,
        r.ModalitaPagamentoId,
        r.ModalitaPagamento.Nome,
        r.ModalitaDestinazioneId,
        r.ModalitaDestinazione?.Nome,
        r.Descrizione,
        r.Frequenza,
        r.Intervallo,
        r.DataInizio,
        r.DataFine,
        r.NumeroOccorrenze,
        r.Attiva,
        r.Conclusa,
        r.ProssimaData,
        r.ProssimeDate(DatePreviste),
        r.OccorrenzeGenerate,
        r.Arretrati(oggi, GeneratoreRicorrenze.MassimoPerChiamata),
        r.FornitoreId,
        r.Fornitore?.Nome,
        r.UtenzaId,
        r.Utenza?.Nome);

    private static ProblemHttpResult NonTrovata() => Problemi.NonTrovato("Ricorrenza non trovata");

    private static ProblemHttpResult NomeDuplicato(string nome) =>
        Problemi.Conflitto($"Esiste già una ricorrenza \"{nome}\".");
}
