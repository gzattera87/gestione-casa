using Casa.Api.Abitazioni;
using Casa.Api.Comune;
using Casa.Api.Movimenti;
using Casa.Api.Soglie;
using Casa.Domain;
using Casa.Domain.Contesto;
using Casa.Infrastructure;
using Casa.Infrastructure.Ripartizione;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.DareAvere;

public sealed record VoceDareAvereDto(
    int Id,
    TipoVoceDareAvere Tipo,
    string Controparte,
    decimal Importo,
    DateOnly Data,
    string? Descrizione,
    bool Saldata,
    DateOnly? DataSaldo,
    int? ModalitaSaldoId,
    string? ModalitaSaldoNome,
    int? MovimentoId)
{
    /// <summary>Soglie di spesa raggiunte dal movimento di saldo: valorizzato solo dal saldo.</summary>
    public List<AvvisoSogliaDto> AvvisiSoglia { get; init; } = [];
}

/// <summary>Totali delle voci aperte; <c>Saldo</c> = crediti − debiti.</summary>
public sealed record TotaliDareAvereDto(decimal Debiti, decimal Crediti, decimal Saldo);

public sealed record ElencoDareAvereDto(List<VoceDareAvereDto> Voci, TotaliDareAvereDto Totali);

/// <summary>Filtro dell'elenco.</summary>
public enum StatoVoceDareAvere
{
    Aperte,
    Saldate,
    Tutte,
}

public sealed record VoceDareAvereRichiesta(
    TipoVoceDareAvere Tipo,
    string Controparte,
    decimal Importo,
    DateOnly Data,
    string? Descrizione = null);

public sealed record SaldoRichiesta(DateOnly Data, int ModalitaPagamentoId);

public sealed record ImpostazioniDareAvereDto(
    int? CategoriaDebitiId,
    string? CategoriaDebitiNome,
    bool? CategoriaDebitiAttiva,
    int? CategoriaCreditiId,
    string? CategoriaCreditiNome,
    bool? CategoriaCreditiAttiva);

/// <summary>Null toglie la configurazione.</summary>
public sealed record ImpostazioniDareAvereRichiesta(int? CategoriaDebitiId = null, int? CategoriaCreditiId = null);

public sealed class VoceDareAvereRichiestaValidator : AbstractValidator<VoceDareAvereRichiesta>
{
    public VoceDareAvereRichiestaValidator()
    {
        RuleFor(r => r.Tipo).IsInEnum().WithMessage("Indicare se è un debito o un credito.");
        RuleFor(r => r.Controparte)
            .NotEmpty().WithMessage("La controparte è obbligatoria.")
            .Must(c => c is null || c.Trim().Length <= VoceDareAvere.LunghezzaControparte)
            .WithMessage($"La controparte ha al massimo {VoceDareAvere.LunghezzaControparte} caratteri.");
        RuleFor(r => r.Importo)
            .GreaterThan(0).WithMessage("L'importo deve essere maggiore di zero.")
            .PrecisionScale(12, 2, ignoreTrailingZeros: true)
            .WithMessage("L'importo ha al massimo 10 cifre intere e 2 decimali.");
        RuleFor(r => r.Data).NotEqual(default(DateOnly)).WithMessage("La data è obbligatoria.");
        RuleFor(r => r.Descrizione).MaximumLength(VoceDareAvere.LunghezzaDescrizione);
    }
}

public sealed class SaldoRichiestaValidator : AbstractValidator<SaldoRichiesta>
{
    public SaldoRichiestaValidator()
    {
        RuleFor(r => r.Data).NotEqual(default(DateOnly)).WithMessage("La data del saldo è obbligatoria.");
        RuleFor(r => r.ModalitaPagamentoId).GreaterThan(0).WithMessage("La modalità di pagamento è obbligatoria.");
    }
}

/// <summary>
/// /api/v1/abitazioni/{abitazioneId}/dare-avere: voci personali (ognuno vede e gestisce solo le proprie,
/// quelle degli altri sono 404) e categorie dei movimenti di saldo (modifica per gli Amministratori).
/// </summary>
public sealed class DareAvereEndpoints : IModuloAbitazione
{
    private const int MassimoControparti = 10;

    public void Map(RouteGroupBuilder abitazione)
    {
        var dareAvere = abitazione.MapGroup("/dare-avere").WithTags("DareAvere");

        dareAvere.MapGet("/", Elenco).WithName("GetDareAvere");
        dareAvere.MapGet("/{id:int}", Dettaglio).WithName("GetVoceDareAvere");
        dareAvere.MapPost("/", Crea).Valida<VoceDareAvereRichiesta>();
        dareAvere.MapPut("/{id:int}", Modifica).Valida<VoceDareAvereRichiesta>();
        dareAvere.MapDelete("/{id:int}", Elimina);
        dareAvere.MapPost("/{id:int}/saldo", Salda).Valida<SaldoRichiesta>();
        dareAvere.MapDelete("/{id:int}/saldo", AnnullaSaldo);
        dareAvere.MapGet("/controparti", Controparti);
        dareAvere.MapGet("/impostazioni", LeggiImpostazioni);
        dareAvere.MapPut("/impostazioni", ModificaImpostazioni).RichiedeAmministratore();
    }

    /// <summary>Unico punto del filtro per proprietario: ogni lettura delle voci passa di qui.</summary>
    private static IQueryable<VoceDareAvere> Proprie(IQueryable<VoceDareAvere> query, int utenteId) =>
        query.Where(v => v.CreatoDaUtenteId == utenteId);

    /// <summary><c>stato</c>: aperte (predefinito), saldate o tutte.</summary>
    private static async Task<Results<Ok<ElencoDareAvereDto>, ValidationProblem>> Elenco(
        CasaDbContext db, IUtenteCorrente utenteCorrente, string? stato, CancellationToken ct)
    {
        // Il binding degli enum in query distingue le maiuscole: la conversione si fa qui.
        var filtro = StatoVoceDareAvere.Aperte;
        if (stato is not null && !Enum.TryParse(stato, ignoreCase: true, out filtro))
        {
            return Problemi.NonValido("stato", "Stato non valido: aperte, saldate o tutte.");
        }

        var proprie = Proprie(db.VociDareAvere.AsNoTracking(), utenteCorrente.Id);
        var filtrate = filtro switch
        {
            StatoVoceDareAvere.Saldate => proprie.Where(v => v.MovimentoId != null),
            StatoVoceDareAvere.Tutte => proprie,
            _ => proprie.Where(v => v.MovimentoId == null),
        };

        var voci = await filtrate
            .OrderByDescending(v => v.Data)
            .ThenByDescending(v => v.Id)
            .Select(Proiezione)
            .ToListAsync(ct);

        // I totali sono sempre quelli delle voci aperte, qualunque sia il filtro.
        var totali = await proprie
            .Where(v => v.MovimentoId == null)
            .GroupBy(v => v.Tipo)
            .Select(g => new { Tipo = g.Key, Totale = g.Sum(v => v.Importo) })
            .ToDictionaryAsync(t => t.Tipo, t => t.Totale, ct);
        var debiti = totali.GetValueOrDefault(TipoVoceDareAvere.Debito);
        var crediti = totali.GetValueOrDefault(TipoVoceDareAvere.Credito);

        return TypedResults.Ok(new ElencoDareAvereDto(voci, new TotaliDareAvereDto(debiti, crediti, crediti - debiti)));
    }

    private static async Task<Results<Ok<VoceDareAvereDto>, ProblemHttpResult>> Dettaglio(
        CasaDbContext db, IUtenteCorrente utenteCorrente, int id, CancellationToken ct)
    {
        var dto = await CaricaDtoAsync(db, id, utenteCorrente.Id, ct);
        return dto is null ? NonTrovata() : TypedResults.Ok(dto);
    }

    private static async Task<Created<VoceDareAvereDto>> Crea(
        CasaDbContext db,
        IUtenteCorrente utenteCorrente,
        int abitazioneId,
        VoceDareAvereRichiesta richiesta,
        CancellationToken ct)
    {
        var voce = new VoceDareAvere { CreatoDaUtenteId = utenteCorrente.Id };
        Applica(voce, richiesta);
        db.VociDareAvere.Add(voce);
        await db.SaveChangesAsync(ct);

        var dto = (await CaricaDtoAsync(db, voce.Id, utenteCorrente.Id, ct))!;
        return TypedResults.Created($"/api/v1/abitazioni/{abitazioneId}/dare-avere/{voce.Id}", dto);
    }

    private static async Task<Results<Ok<VoceDareAvereDto>, ProblemHttpResult>> Modifica(
        CasaDbContext db,
        IUtenteCorrente utenteCorrente,
        int id,
        VoceDareAvereRichiesta richiesta,
        CancellationToken ct)
    {
        var voce = await Proprie(db.VociDareAvere, utenteCorrente.Id).SingleOrDefaultAsync(v => v.Id == id, ct);
        if (voce is null)
        {
            return NonTrovata();
        }
        if (voce.MovimentoId is not null)
        {
            return Problemi.Conflitto("La voce è saldata: per modificarla annulla prima il saldo.");
        }

        Applica(voce, richiesta);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok((await CaricaDtoAsync(db, id, utenteCorrente.Id, ct))!);
    }

    /// <summary>Elimina la voce e, se saldata, il movimento collegato.</summary>
    private static async Task<Results<NoContent, ProblemHttpResult>> Elimina(
        CasaDbContext db, IUtenteCorrente utenteCorrente, int id, CancellationToken ct)
    {
        var voce = await Proprie(db.VociDareAvere.Include(v => v.Movimento), utenteCorrente.Id)
            .SingleOrDefaultAsync(v => v.Id == id, ct);
        if (voce is null)
        {
            return NonTrovata();
        }

        await using var transazione = await db.Database.BeginTransactionAsync(ct);
        var movimento = voce.Movimento;
        db.VociDareAvere.Remove(voce);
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
    /// Salda la voce creando nella stessa transazione il movimento collegato nella categoria configurata.
    /// L'uscita di un debito è a carico del solo proprietario (divisione Personale).
    /// </summary>
    private static async Task<Results<Ok<VoceDareAvereDto>, ProblemHttpResult, ValidationProblem>> Salda(
        CasaDbContext db,
        IUtenteCorrente utenteCorrente,
        IAbitazioneCorrente abitazioneCorrente,
        IAvvisiSoglia avvisiSoglia,
        RipartizioneMovimenti ripartizione,
        int id,
        SaldoRichiesta richiesta,
        CancellationToken ct)
    {
        var utenteId = utenteCorrente.Id;
        var voce = await Proprie(db.VociDareAvere, utenteId).SingleOrDefaultAsync(v => v.Id == id, ct);
        if (voce is null)
        {
            return NonTrovata();
        }
        if (voce.MovimentoId is not null)
        {
            return Problemi.Conflitto("La voce è già saldata.");
        }

        var impostazioni = await CaricaImpostazioniAsync(db, abitazioneCorrente.Id, ct);
        var (categoriaId, attiva, nomeCategoria) = voce.Tipo == TipoVoceDareAvere.Debito
            ? (impostazioni.CategoriaDebitiId, impostazioni.CategoriaDebitiAttiva, "debiti")
            : (impostazioni.CategoriaCreditiId, impostazioni.CategoriaCreditiAttiva, "crediti");
        if (categoriaId is null || attiva != true)
        {
            return Problemi.Conflitto(
                $"La categoria per i {nomeCategoria} non è configurata o è disattivata: impostala nelle impostazioni dare/avere dell'abitazione.");
        }

        var movimento = voce.CreaMovimento(richiesta.Data, richiesta.ModalitaPagamentoId, categoriaId.Value);

        // Stessi controlli di un movimento inserito a mano, compresa la modalità delle entrate.
        var errori = await db.VerificaRiferimentiAsync(
            new DatiSaldo(movimento), AnagraficheAssociate.Nessuna, ct, utenteId);
        if (errori.Count > 0)
        {
            return TypedResults.ValidationProblem(errori);
        }

        // Le entrate restano comunque fuori dalla ripartizione.
        errori = await ripartizione.ApplicaAsync(
            movimento, new DatiRipartizione(new PagatoDaRichiesta(utenteId), DivisioneSpesa.Personale), ct);
        if (errori.Count > 0)
        {
            return TypedResults.ValidationProblem(errori);
        }

        await using (var transazione = await db.Database.BeginTransactionAsync(ct))
        {
            db.Movimenti.Add(movimento);
            await db.SaveChangesAsync(ct);

            voce.MovimentoId = movimento.Id;
            await db.SaveChangesAsync(ct);
            await transazione.CommitAsync(ct);
        }

        return TypedResults.Ok((await CaricaDtoAsync(db, id, utenteId, ct))! with
        {
            AvvisiSoglia = await avvisiSoglia.CalcolaAsync(movimento.CategoriaId, movimento.Tipo, movimento.Data, ct),
        });
    }

    /// <summary>Annulla il saldo eliminando il movimento collegato: la voce torna aperta.</summary>
    private static async Task<Results<Ok<VoceDareAvereDto>, ProblemHttpResult>> AnnullaSaldo(
        CasaDbContext db, IUtenteCorrente utenteCorrente, int id, CancellationToken ct)
    {
        var voce = await Proprie(db.VociDareAvere.Include(v => v.Movimento), utenteCorrente.Id)
            .SingleOrDefaultAsync(v => v.Id == id, ct);
        if (voce is null)
        {
            return NonTrovata();
        }
        if (voce.Movimento is not { } movimento)
        {
            return Problemi.Conflitto("La voce non è saldata.");
        }

        await using (var transazione = await db.Database.BeginTransactionAsync(ct))
        {
            voce.Movimento = null;
            voce.MovimentoId = null;
            await db.SaveChangesAsync(ct);

            db.Movimenti.Remove(movimento);
            await db.SaveChangesAsync(ct);
            await transazione.CommitAsync(ct);
        }

        return TypedResults.Ok((await CaricaDtoAsync(db, id, utenteCorrente.Id, ct))!);
    }

    /// <summary>Controparti già usate nelle proprie voci, senza doppioni per maiuscole/minuscole.</summary>
    private static async Task<Ok<List<string>>> Controparti(
        CasaDbContext db, IUtenteCorrente utenteCorrente, string? testo, CancellationToken ct)
    {
        var cercato = testo?.Trim() ?? "";
        // Le voci di una persona sono poche: il filtro e i doppioni si risolvono in memoria,
        // dalla più recente, così vince l'ultima grafia usata.
        var usate = await Proprie(db.VociDareAvere.AsNoTracking(), utenteCorrente.Id)
            .OrderByDescending(v => v.Data)
            .ThenByDescending(v => v.Id)
            .Select(v => v.Controparte)
            .ToListAsync(ct);

        return TypedResults.Ok(usate
            .Where(c => c.Contains(cercato, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .Take(MassimoControparti)
            .ToList());
    }

    private static async Task<Ok<ImpostazioniDareAvereDto>> LeggiImpostazioni(
        CasaDbContext db, IAbitazioneCorrente corrente, CancellationToken ct) =>
        TypedResults.Ok(await CaricaImpostazioniAsync(db, corrente.Id, ct));

    /// <summary>
    /// Le categorie devono essere dell'abitazione, del tipo giusto e attive; una disattivata già
    /// configurata resta accettata se invariata.
    /// </summary>
    private static async Task<Results<Ok<ImpostazioniDareAvereDto>, ValidationProblem>> ModificaImpostazioni(
        CasaDbContext db, IAbitazioneCorrente corrente, ImpostazioniDareAvereRichiesta richiesta, CancellationToken ct)
    {
        var abitazione = await db.Abitazioni.SingleAsync(a => a.Id == corrente.Id, ct);
        var errori = new Dictionary<string, string[]>();

        await VerificaCategoriaAsync(
            db, "categoriaDebitiId", richiesta.CategoriaDebitiId, abitazione.CategoriaDebitiId, TipoMovimento.Uscita, errori, ct);
        await VerificaCategoriaAsync(
            db, "categoriaCreditiId", richiesta.CategoriaCreditiId, abitazione.CategoriaCreditiId, TipoMovimento.Entrata, errori, ct);
        if (errori.Count > 0)
        {
            return TypedResults.ValidationProblem(errori);
        }

        abitazione.CategoriaDebitiId = richiesta.CategoriaDebitiId;
        abitazione.CategoriaCreditiId = richiesta.CategoriaCreditiId;
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await CaricaImpostazioniAsync(db, abitazione.Id, ct));
    }

    private static async Task VerificaCategoriaAsync(
        CasaDbContext db,
        string campo,
        int? categoriaId,
        int? giaConfigurata,
        TipoMovimento tipo,
        Dictionary<string, string[]> errori,
        CancellationToken ct)
    {
        if (categoriaId is null)
        {
            return;
        }

        // Il filtro globale esclude le categorie delle altre abitazioni.
        var categoria = await db.Categorie.AsNoTracking()
            .Where(c => c.Id == categoriaId)
            .Select(c => new { c.Tipo, c.Attiva })
            .SingleOrDefaultAsync(ct);
        if (categoria is null)
        {
            errori[campo] = ["La categoria non esiste in questa abitazione."];
        }
        else if (categoria.Tipo != tipo)
        {
            errori[campo] = [$"Serve una categoria di tipo {tipo}."];
        }
        else if (!categoria.Attiva && categoriaId != giaConfigurata)
        {
            errori[campo] = ["La categoria è disattivata."];
        }
    }

    private static async Task<ImpostazioniDareAvereDto> CaricaImpostazioniAsync(
        CasaDbContext db, int abitazioneId, CancellationToken ct)
    {
        var configurate = await db.Abitazioni.AsNoTracking()
            .Where(a => a.Id == abitazioneId)
            .Select(a => new { a.CategoriaDebitiId, a.CategoriaCreditiId })
            .SingleAsync(ct);
        var categorie = await db.Categorie.AsNoTracking()
            .Where(c => c.Id == configurate.CategoriaDebitiId || c.Id == configurate.CategoriaCreditiId)
            .Select(c => new { c.Id, c.Nome, c.Attiva })
            .ToListAsync(ct);
        var debiti = categorie.SingleOrDefault(c => c.Id == configurate.CategoriaDebitiId);
        var crediti = categorie.SingleOrDefault(c => c.Id == configurate.CategoriaCreditiId);

        return new ImpostazioniDareAvereDto(
            debiti?.Id, debiti?.Nome, debiti?.Attiva,
            crediti?.Id, crediti?.Nome, crediti?.Attiva);
    }

    private static void Applica(VoceDareAvere voce, VoceDareAvereRichiesta richiesta)
    {
        voce.Tipo = richiesta.Tipo;
        voce.Controparte = richiesta.Controparte.Trim();
        voce.Importo = richiesta.Importo;
        voce.Data = richiesta.Data;
        voce.Descrizione = VerificheMovimento.PulisciDescrizione(richiesta.Descrizione);
    }

    private static Task<VoceDareAvereDto?> CaricaDtoAsync(CasaDbContext db, int id, int utenteId, CancellationToken ct) =>
        Proprie(db.VociDareAvere.AsNoTracking(), utenteId)
            .Where(v => v.Id == id)
            .Select(Proiezione)
            .SingleOrDefaultAsync(ct);

    private static readonly System.Linq.Expressions.Expression<Func<VoceDareAvere, VoceDareAvereDto>> Proiezione =
        v => new VoceDareAvereDto(
            v.Id,
            v.Tipo,
            v.Controparte,
            v.Importo,
            v.Data,
            v.Descrizione,
            v.MovimentoId != null,
            v.Movimento == null ? null : v.Movimento.Data,
            v.Movimento == null ? null : v.Movimento.ModalitaPagamentoId,
            v.Movimento == null ? null : v.Movimento.ModalitaPagamento.Nome,
            v.MovimentoId);

    private static ProblemHttpResult NonTrovata() => Problemi.NonTrovato("Voce non trovata");

    /// <summary>Il movimento di saldo visto dalle verifiche comuni sui riferimenti.</summary>
    private sealed class DatiSaldo(Movimento movimento) : IDatiMovimento
    {
        public TipoMovimento Tipo => movimento.Tipo;
        public decimal Importo => movimento.Importo;
        public int? CategoriaId => movimento.CategoriaId;
        public int ModalitaPagamentoId => movimento.ModalitaPagamentoId;
        public int? ModalitaDestinazioneId => null;
        public int? FornitoreId => null;
        public string? Descrizione => movimento.Descrizione;
    }
}
