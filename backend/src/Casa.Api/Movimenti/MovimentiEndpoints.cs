using Casa.Api.Abitazioni;
using Casa.Api.Comune;
using Casa.Api.Soglie;
using Casa.Domain;
using Casa.Domain.Contesto;
using Casa.Infrastructure;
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
    int? BollettaId = null)
{
    /// <summary>Soglie di spesa raggiunte: valorizzato solo in creazione e modifica.</summary>
    public List<AvvisoSogliaDto> AvvisiSoglia { get; init; } = [];
}

/// <summary>Movimenti di un mese con i totali (dei soli movimenti filtrati). I giroconti non sono né entrate né uscite.</summary>
public sealed record MovimentiMeseDto(
    int Anno,
    int Mese,
    List<MovimentoDto> Movimenti,
    decimal TotaleEntrate,
    decimal TotaleUscite,
    decimal Saldo);

/// <summary>Body di creazione e modifica. Per il giroconto <c>ModalitaPagamentoId</c> è l'origine.</summary>
public sealed record MovimentoRichiesta(
    TipoMovimento Tipo,
    DateOnly Data,
    decimal Importo,
    int? CategoriaId,
    int ModalitaPagamentoId,
    int? ModalitaDestinazioneId = null,
    string? Descrizione = null);

public sealed class MovimentoRichiestaValidator : AbstractValidator<MovimentoRichiesta>
{
    public MovimentoRichiestaValidator()
    {
        RuleFor(r => r.Tipo).IsInEnum();
        RuleFor(r => r.Data).NotEqual(default(DateOnly)).WithMessage("La data è obbligatoria.");
        RuleFor(r => r.Importo)
            .GreaterThan(0).WithMessage("L'importo deve essere maggiore di zero.")
            .PrecisionScale(12, 2, ignoreTrailingZeros: true)
            .WithMessage("L'importo ha al massimo 10 cifre intere e 2 decimali.");
        RuleFor(r => r.ModalitaPagamentoId).GreaterThan(0).WithMessage("La modalità di pagamento è obbligatoria.");
        RuleFor(r => r.Descrizione).MaximumLength(Movimento.LunghezzaDescrizione);

        When(r => r.Tipo is TipoMovimento.Entrata or TipoMovimento.Uscita, () =>
        {
            RuleFor(r => r.CategoriaId).NotNull().WithMessage("La categoria è obbligatoria.");
            RuleFor(r => r.ModalitaDestinazioneId).Null().WithMessage("Solo un giroconto ha una modalità di destinazione.");
        });

        When(r => r.Tipo == TipoMovimento.Giroconto, () =>
        {
            RuleFor(r => r.CategoriaId).Null().WithMessage("Un giroconto non ha categoria.");
            RuleFor(r => r.ModalitaDestinazioneId)
                .NotNull().WithMessage("La modalità di destinazione è obbligatoria.")
                .NotEqual(r => r.ModalitaPagamentoId).WithMessage("Origine e destinazione devono essere diverse.");
        });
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
        TimeProvider timeProvider,
        int? anno,
        int? mese,
        TipoMovimento? tipo,
        int? categoriaId,
        int? modalitaId,
        int? creatoDa,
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
        var query = db.Movimenti.AsNoTracking().Where(x => x.Data >= inizio && x.Data < fine);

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
        CasaDbContext db, int id, CancellationToken ct)
    {
        var dto = await CaricaDtoAsync(db, id, ct);
        return dto is null ? NonTrovato() : TypedResults.Ok(dto);
    }

    private static async Task<Results<Created<MovimentoDto>, ValidationProblem>> Crea(
        CasaDbContext db,
        IUtenteCorrente utenteCorrente,
        IAvvisiSoglia avvisiSoglia,
        int abitazioneId,
        MovimentoRichiesta richiesta,
        CancellationToken ct)
    {
        var errori = await VerificaRiferimentiAsync(db, richiesta, esistente: null, ct);
        if (errori.Count > 0)
        {
            return TypedResults.ValidationProblem(errori);
        }

        var movimento = new Movimento { CreatoDaUtenteId = utenteCorrente.Id };
        Applica(movimento, richiesta);
        db.Movimenti.Add(movimento);
        await db.SaveChangesAsync(ct);

        var dto = (await CaricaDtoAsync(db, movimento.Id, ct))! with
        {
            AvvisiSoglia = await avvisiSoglia.CalcolaAsync(movimento.CategoriaId, movimento.Tipo, movimento.Data, ct),
        };
        return TypedResults.Created($"/api/v1/abitazioni/{abitazioneId}/movimenti/{movimento.Id}", dto);
    }

    /// <summary>Qualsiasi membro modifica qualsiasi movimento dell'abitazione; l'autore resta quello originale.</summary>
    private static async Task<Results<Ok<MovimentoDto>, ProblemHttpResult, ValidationProblem>> Modifica(
        CasaDbContext db, IAvvisiSoglia avvisiSoglia, int id, MovimentoRichiesta richiesta, CancellationToken ct)
    {
        var movimento = await db.Movimenti.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (movimento is null)
        {
            return NonTrovato();
        }
        if (await DiBollettaAsync(db, id, ct))
        {
            return CollegatoABolletta("modificarlo");
        }

        var errori = await VerificaRiferimentiAsync(db, richiesta, movimento, ct);
        if (errori.Count > 0)
        {
            return TypedResults.ValidationProblem(errori);
        }

        Applica(movimento, richiesta);
        await db.SaveChangesAsync(ct);

        // Si valuta solo la situazione nuova (categoria e data dopo la modifica).
        return TypedResults.Ok((await CaricaDtoAsync(db, id, ct))! with
        {
            AvvisiSoglia = await avvisiSoglia.CalcolaAsync(movimento.CategoriaId, movimento.Tipo, movimento.Data, ct),
        });
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Elimina(CasaDbContext db, int id, CancellationToken ct)
    {
        if (await DiBollettaAsync(db, id, ct))
        {
            return CollegatoABolletta("eliminarlo");
        }

        // Il vincolo FK della bolletta impedisce comunque di eliminare un movimento pagato nel frattempo.
        var eliminati = await db.Movimenti.Where(x => x.Id == id).ExecuteDeleteAsync(ct);
        return eliminati == 0 ? NonTrovato() : TypedResults.NoContent();
    }

    /// <summary>Un movimento che paga una bolletta si gestisce solo dalla bolletta (modifica, annullamento pagamento).</summary>
    private static Task<bool> DiBollettaAsync(CasaDbContext db, int id, CancellationToken ct) =>
        db.Bollette.AnyAsync(b => b.MovimentoId == id, ct);

    private static ProblemHttpResult CollegatoABolletta(string azione) =>
        Problemi.Conflitto(
            $"Il movimento è il pagamento di una bolletta: per {azione} modifica la bolletta o annullane il pagamento dalla scheda Bollette.");

    /// <summary>
    /// Le anagrafiche devono esistere nell'abitazione corrente (il filtro globale esclude le altre),
    /// la categoria deve essere del tipo del movimento ed entrambe devono essere attive.
    /// In modifica si accetta un'anagrafica disattivata se è quella già associata al movimento.
    /// </summary>
    private static async Task<Dictionary<string, string[]>> VerificaRiferimentiAsync(
        CasaDbContext db, MovimentoRichiesta richiesta, Movimento? esistente, CancellationToken ct)
    {
        var errori = new Dictionary<string, string[]>();

        if (richiesta.CategoriaId is { } categoriaId)
        {
            var categoria = await db.Categorie.AsNoTracking()
                .Where(c => c.Id == categoriaId)
                .Select(c => new { c.Tipo, c.Attiva })
                .SingleOrDefaultAsync(ct);
            if (categoria is null)
            {
                errori["categoriaId"] = ["La categoria non esiste in questa abitazione."];
            }
            else if (categoria.Tipo != richiesta.Tipo)
            {
                errori["categoriaId"] = [$"La categoria è di tipo {categoria.Tipo}, il movimento di tipo {richiesta.Tipo}."];
            }
            else if (!categoria.Attiva && esistente?.CategoriaId != categoriaId)
            {
                errori["categoriaId"] = ["La categoria è disattivata."];
            }
        }

        await VerificaModalitaAsync(db, "modalitaPagamentoId", richiesta.ModalitaPagamentoId,
            [esistente?.ModalitaPagamentoId, esistente?.ModalitaDestinazioneId], errori, ct);
        if (richiesta.ModalitaDestinazioneId is { } destinazioneId)
        {
            await VerificaModalitaAsync(db, "modalitaDestinazioneId", destinazioneId,
                [esistente?.ModalitaPagamentoId, esistente?.ModalitaDestinazioneId], errori, ct);
        }

        return errori;
    }

    private static async Task VerificaModalitaAsync(
        CasaDbContext db,
        string campo,
        int modalitaId,
        int?[] giaAssociate,
        Dictionary<string, string[]> errori,
        CancellationToken ct)
    {
        var attiva = await db.ModalitaPagamento.AsNoTracking()
            .Where(m => m.Id == modalitaId)
            .Select(m => (bool?)m.Attiva)
            .SingleOrDefaultAsync(ct);
        if (attiva is null)
        {
            errori[campo] = ["La modalità di pagamento non esiste in questa abitazione."];
        }
        else if (attiva == false && !giaAssociate.Contains(modalitaId))
        {
            errori[campo] = ["La modalità di pagamento è disattivata."];
        }
    }

    private static void Applica(Movimento movimento, MovimentoRichiesta richiesta)
    {
        movimento.Tipo = richiesta.Tipo;
        movimento.Data = richiesta.Data;
        movimento.Importo = richiesta.Importo;
        movimento.CategoriaId = richiesta.CategoriaId;
        movimento.ModalitaPagamentoId = richiesta.ModalitaPagamentoId;
        movimento.ModalitaDestinazioneId = richiesta.ModalitaDestinazioneId;
        movimento.Descrizione = string.IsNullOrWhiteSpace(richiesta.Descrizione) ? null : richiesta.Descrizione.Trim();
    }

    /// <summary>Rende letterali i caratteri speciali di LIKE (%, _ e il carattere di escape).</summary>
    private static string EscapeLike(string testo) =>
        testo.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private static Task<MovimentoDto?> CaricaDtoAsync(CasaDbContext db, int id, CancellationToken ct) =>
        db.Movimenti.AsNoTracking().Where(x => x.Id == id).Select(Proiezione).SingleOrDefaultAsync(ct);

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
            x.Bolletta == null ? null : x.Bolletta.Id);

    private static ProblemHttpResult NonTrovato() => Problemi.NonTrovato("Movimento non trovato");
}
