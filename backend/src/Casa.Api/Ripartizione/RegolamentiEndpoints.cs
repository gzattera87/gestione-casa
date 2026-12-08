using Casa.Api.Abitazioni;
using Casa.Api.Comune;
using Casa.Domain;
using Casa.Domain.Contesto;
using Casa.Infrastructure;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Ripartizione;

public sealed record RegolamentoDto(
    int Id,
    int DaUtenteId,
    string DaNome,
    int AUtenteId,
    string ANome,
    decimal Importo,
    DateOnly Data,
    string? Nota,
    int CreatoDaUtenteId,
    string CreatoDaNome,
    DateTimeOffset CreatoIl,
    DateTimeOffset ModificatoIl);

public sealed record RegolamentoRichiesta(int DaUtenteId, int AUtenteId, decimal Importo, DateOnly Data, string? Nota = null);

public sealed class RegolamentoRichiestaValidator : AbstractValidator<RegolamentoRichiesta>
{
    public RegolamentoRichiestaValidator()
    {
        RuleFor(r => r.DaUtenteId).GreaterThan(0).WithMessage("Indicare chi ha dato il denaro.");
        RuleFor(r => r.AUtenteId)
            .GreaterThan(0).WithMessage("Indicare chi ha ricevuto il denaro.")
            .NotEqual(r => r.DaUtenteId).WithMessage("Chi dà e chi riceve devono essere persone diverse.");
        RuleFor(r => r.Importo)
            .GreaterThan(0).WithMessage("L'importo deve essere maggiore di zero.")
            .PrecisionScale(12, 2, ignoreTrailingZeros: true)
            .WithMessage("L'importo ha al massimo 10 cifre intere e 2 decimali.");
        RuleFor(r => r.Data).NotEqual(default(DateOnly)).WithMessage("La data è obbligatoria.");
        RuleFor(r => r.Nota).MaximumLength(Regolamento.LunghezzaNota);
    }
}

/// <summary>
/// /api/v1/abitazioni/{abitazioneId}/ripartizione/regolamenti: denaro dato tra i membri per pareggiare
/// i conti. Ogni membro li gestisce; non sono movimenti e cambiano solo i saldi tra i membri.
/// </summary>
public sealed class RegolamentiEndpoints : IModuloAbitazione
{
    public void Map(RouteGroupBuilder abitazione)
    {
        var regolamenti = abitazione.MapGroup("/ripartizione/regolamenti").WithTags("Ripartizione");

        regolamenti.MapGet("/", Elenco).WithName("GetRegolamenti");
        regolamenti.MapPost("/", Crea).Valida<RegolamentoRichiesta>();
        regolamenti.MapPut("/{id:int}", Modifica).Valida<RegolamentoRichiesta>();
        regolamenti.MapDelete("/{id:int}", Elimina);
    }

    private static async Task<Ok<List<RegolamentoDto>>> Elenco(CasaDbContext db, CancellationToken ct) =>
        TypedResults.Ok(await db.Regolamenti.AsNoTracking()
            .OrderByDescending(r => r.Data)
            .ThenByDescending(r => r.Id)
            .Select(Proiezione)
            .ToListAsync(ct));

    private static async Task<Results<Created<RegolamentoDto>, ValidationProblem>> Crea(
        CasaDbContext db,
        IAbitazioneCorrente corrente,
        IUtenteCorrente utenteCorrente,
        RegolamentoRichiesta richiesta,
        CancellationToken ct)
    {
        if (await VerificaPersoneAsync(db, corrente.Id, richiesta, ct) is { } errore)
        {
            return errore;
        }

        var regolamento = new Regolamento { CreatoDaUtenteId = utenteCorrente.Id };
        Applica(regolamento, richiesta);
        db.Regolamenti.Add(regolamento);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created(
            $"/api/v1/abitazioni/{corrente.Id}/ripartizione/regolamenti/{regolamento.Id}",
            (await CaricaDtoAsync(db, regolamento.Id, ct))!);
    }

    private static async Task<Results<Ok<RegolamentoDto>, ProblemHttpResult, ValidationProblem>> Modifica(
        CasaDbContext db, IAbitazioneCorrente corrente, int id, RegolamentoRichiesta richiesta, CancellationToken ct)
    {
        var regolamento = await db.Regolamenti.SingleOrDefaultAsync(r => r.Id == id, ct);
        if (regolamento is null)
        {
            return NonTrovato();
        }
        if (await VerificaPersoneAsync(db, corrente.Id, richiesta, ct) is { } errore)
        {
            return errore;
        }

        Applica(regolamento, richiesta);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok((await CaricaDtoAsync(db, id, ct))!);
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Elimina(CasaDbContext db, int id, CancellationToken ct)
    {
        var eliminati = await db.Regolamenti.Where(r => r.Id == id).ExecuteDeleteAsync(ct);
        return eliminati == 0 ? NonTrovato() : TypedResults.NoContent();
    }

    /// <summary>Entrambe le persone devono essere o essere state membri dell'abitazione.</summary>
    private static async Task<ValidationProblem?> VerificaPersoneAsync(
        CasaDbContext db, int abitazioneId, RegolamentoRichiesta richiesta, CancellationToken ct)
    {
        var errori = new Dictionary<string, string[]>();
        if (!await Partecipanti.EPartecipanteAsync(db, abitazioneId, richiesta.DaUtenteId, ct))
        {
            errori["daUtenteId"] = ["La persona non è membro dell'abitazione."];
        }
        if (!await Partecipanti.EPartecipanteAsync(db, abitazioneId, richiesta.AUtenteId, ct))
        {
            errori["aUtenteId"] = ["La persona non è membro dell'abitazione."];
        }
        return errori.Count > 0 ? TypedResults.ValidationProblem(errori) : null;
    }

    private static void Applica(Regolamento regolamento, RegolamentoRichiesta richiesta)
    {
        regolamento.DaUtenteId = richiesta.DaUtenteId;
        regolamento.AUtenteId = richiesta.AUtenteId;
        regolamento.Importo = richiesta.Importo;
        regolamento.Data = richiesta.Data;
        regolamento.Nota = string.IsNullOrWhiteSpace(richiesta.Nota) ? null : richiesta.Nota.Trim();
    }

    private static Task<RegolamentoDto?> CaricaDtoAsync(CasaDbContext db, int id, CancellationToken ct) =>
        db.Regolamenti.AsNoTracking().Where(r => r.Id == id).Select(Proiezione).SingleOrDefaultAsync(ct);

    private static readonly System.Linq.Expressions.Expression<Func<Regolamento, RegolamentoDto>> Proiezione =
        r => new RegolamentoDto(
            r.Id,
            r.DaUtenteId,
            r.Da.NomeVisualizzato ?? r.Da.Email,
            r.AUtenteId,
            r.A.NomeVisualizzato ?? r.A.Email,
            r.Importo,
            r.Data,
            r.Nota,
            r.CreatoDaUtenteId,
            r.CreatoDa.NomeVisualizzato ?? r.CreatoDa.Email,
            r.CreatoIl,
            r.ModificatoIl);

    private static ProblemHttpResult NonTrovato() => Problemi.NonTrovato("Regolamento non trovato");
}
