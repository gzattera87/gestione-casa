using Casa.Api.Abitazioni;
using Casa.Api.Comune;
using Casa.Domain;
using Casa.Domain.Contesto;
using Casa.Infrastructure;
using Casa.Infrastructure.Ripartizione;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Ripartizione;

/// <summary>Peso di un membro attuale con la percentuale delle spese divise in parti che gli spetta.</summary>
public sealed record QuotaMembroDto(int UtenteId, string Nome, int Peso, decimal Percentuale);

public sealed record ImpostazioniRipartizioneDto(bool Attiva, DateOnly? Dal, List<QuotaMembroDto> Quote);

public sealed record PesoRichiesta(int UtenteId, int Peso);

/// <summary>I membri non elencati in <c>Quote</c> mantengono il loro peso (1 se non l'hanno ancora).</summary>
public sealed record ImpostazioniRipartizioneRichiesta(bool Attiva, DateOnly? Dal, List<PesoRichiesta>? Quote = null);

public sealed class ImpostazioniRipartizioneRichiestaValidator : AbstractValidator<ImpostazioniRipartizioneRichiesta>
{
    public ImpostazioniRipartizioneRichiestaValidator()
    {
        When(r => r.Attiva, () =>
            RuleFor(r => r.Dal).NotNull().WithMessage("Indicare la data da cui vale la ripartizione."));
        RuleForEach(r => r.Quote).ChildRules(q =>
            q.RuleFor(p => p.Peso)
                .InclusiveBetween(0, QuotaMembro.PesoMassimo)
                .WithMessage($"Il peso è un intero da 0 a {QuotaMembro.PesoMassimo}."));
        RuleFor(r => r.Quote)
            .Must(q => q is null || q.Select(p => p.UtenteId).Distinct().Count() == q.Count)
            .WithMessage("Un membro compare più volte.");
    }
}

/// <summary>/api/v1/abitazioni/{abitazioneId}/ripartizione: impostazioni (lettura per tutti, modifica per gli Amministratori).</summary>
public sealed class ImpostazioniEndpoints : IModuloAbitazione
{
    public void Map(RouteGroupBuilder abitazione)
    {
        var ripartizione = abitazione.MapGroup("/ripartizione").WithTags("Ripartizione");

        ripartizione.MapGet("/", Leggi).WithName("GetRipartizione");
        ripartizione.MapPut("/", Modifica).RichiedeAmministratore().Valida<ImpostazioniRipartizioneRichiesta>();
    }

    private static async Task<Ok<ImpostazioniRipartizioneDto>> Leggi(
        CasaDbContext db, IAbitazioneCorrente corrente, CancellationToken ct) =>
        TypedResults.Ok(await CaricaAsync(db, corrente.Id, ct));

    /// <summary>Alla prima configurazione ogni membro riceve peso 1; almeno un peso deve essere maggiore di zero.</summary>
    private static async Task<Results<Ok<ImpostazioniRipartizioneDto>, ValidationProblem>> Modifica(
        CasaDbContext db, IAbitazioneCorrente corrente, ImpostazioniRipartizioneRichiesta richiesta, CancellationToken ct)
    {
        var abitazioneId = corrente.Id;
        var membri = await PesiMembri.CorrentiAsync(db, abitazioneId, ct);
        var membriIds = membri.Select(m => m.UtenteId).ToHashSet();
        var indicati = (richiesta.Quote ?? []).ToDictionary(q => q.UtenteId, q => (short)q.Peso);

        if (indicati.Keys.Any(id => !membriIds.Contains(id)))
        {
            return Problemi.NonValido("quote", "I pesi devono riguardare membri dell'abitazione.");
        }

        var pesi = membri.ToDictionary(m => m.UtenteId, m => indicati.GetValueOrDefault(m.UtenteId, m.Peso));
        if (pesi.Values.All(p => p == 0))
        {
            return Problemi.NonValido("quote", "Almeno un membro deve avere un peso maggiore di zero.");
        }

        var abitazione = await db.Abitazioni.SingleAsync(a => a.Id == abitazioneId, ct);
        abitazione.RipartizioneAttiva = richiesta.Attiva;
        abitazione.RipartizioneDal = richiesta.Dal;

        var righe = await db.QuoteMembri.ToListAsync(ct);
        foreach (var (utenteId, peso) in pesi)
        {
            if (righe.SingleOrDefault(r => r.UtenteId == utenteId) is { } riga)
            {
                riga.Peso = peso;
            }
            else
            {
                db.QuoteMembri.Add(new QuotaMembro { UtenteId = utenteId, Peso = peso });
            }
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await CaricaAsync(db, abitazioneId, ct));
    }

    private static async Task<ImpostazioniRipartizioneDto> CaricaAsync(CasaDbContext db, int abitazioneId, CancellationToken ct)
    {
        var impostazioni = await db.Abitazioni.AsNoTracking()
            .Where(a => a.Id == abitazioneId)
            .Select(a => new { a.RipartizioneAttiva, a.RipartizioneDal })
            .SingleAsync(ct);
        var membri = await PesiMembri.CorrentiAsync(db, abitazioneId, ct);
        var totale = membri.Sum(m => m.Peso);

        var quote = membri
            .Select(m => new QuotaMembroDto(
                m.UtenteId,
                m.Nome,
                m.Peso,
                totale == 0 ? 0 : Math.Round(m.Peso * 100m / totale, 2, MidpointRounding.AwayFromZero)))
            .ToList();
        return new ImpostazioniRipartizioneDto(impostazioni.RipartizioneAttiva, impostazioni.RipartizioneDal, quote);
    }
}
