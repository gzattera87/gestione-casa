using Casa.Api.Abitazioni;
using Casa.Api.Comune;
using Casa.Domain;
using Casa.Domain.Contesto;
using Casa.Infrastructure;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Ripartizione;

/// <summary>Saldo di una persona: positivo se deve ricevere, negativo se deve dare.</summary>
public sealed record SaldoMembroDto(
    int UtenteId,
    string Nome,
    bool ExMembro,
    decimal Pagato,
    decimal Dovuto,
    decimal RegolatoDato,
    decimal RegolatoRicevuto,
    decimal Saldo);

public sealed record TrasferimentoDto(int DaUtenteId, string DaNome, int AUtenteId, string ANome, decimal Importo);

public sealed record SaldiRipartizioneDto(DateOnly? Al, List<SaldoMembroDto> Membri, List<TrasferimentoDto> Trasferimenti);

/// <summary>Uscita ripartita vista da una persona: <c>Quota</c> è la sua parte (0 se ha solo pagato).</summary>
public sealed record UscitaRipartitaDto(
    int MovimentoId,
    DateOnly Data,
    decimal Importo,
    string? CategoriaNome,
    string? Descrizione,
    int PagatoDaUtenteId,
    string PagatoDaNome,
    DivisioneSpesa Divisione,
    decimal Quota);

public sealed record DettaglioRipartizioneDto(
    int UtenteId,
    string Nome,
    int Anno,
    int Mese,
    List<UscitaRipartitaDto> Uscite,
    decimal Pagato,
    decimal Dovuto);

/// <summary>/api/v1/abitazioni/{abitazioneId}/ripartizione/saldi e /dettaglio.</summary>
public sealed class ContiEndpoints : IModuloAbitazione
{
    public void Map(RouteGroupBuilder abitazione)
    {
        var ripartizione = abitazione.MapGroup("/ripartizione").WithTags("Ripartizione");

        ripartizione.MapGet("/saldi", Saldi).WithName("GetSaldiRipartizione");
        ripartizione.MapGet("/dettaglio", Dettaglio).WithName("GetDettaglioRipartizione");
    }

    /// <summary>
    /// Saldi con tre query aggregate (pagato, dovuto, regolamenti). Compaiono tutti i membri attuali
    /// e gli ex membri finché il loro saldo non è zero.
    /// </summary>
    private static async Task<Ok<SaldiRipartizioneDto>> Saldi(
        CasaDbContext db, IAbitazioneCorrente corrente, DateOnly? al, CancellationToken ct)
    {
        var pagato = await db.Movimenti.AsNoTracking()
            .Where(m => m.Divisione != null && m.PagatoDaUtenteId != null && (al == null || m.Data <= al))
            .GroupBy(m => m.PagatoDaUtenteId!.Value)
            .Select(g => new { UtenteId = g.Key, Totale = g.Sum(m => m.Importo) })
            .ToDictionaryAsync(x => x.UtenteId, x => x.Totale, ct);

        var dovuto = await db.QuoteMovimenti.AsNoTracking()
            .Where(q => al == null || q.Movimento.Data <= al)
            .GroupBy(q => q.UtenteId)
            .Select(g => new { UtenteId = g.Key, Totale = g.Sum(q => q.Importo) })
            .ToDictionaryAsync(x => x.UtenteId, x => x.Totale, ct);

        var regolamenti = await db.Regolamenti.AsNoTracking()
            .Where(r => al == null || r.Data <= al)
            .GroupBy(r => new { r.DaUtenteId, r.AUtenteId })
            .Select(g => new { g.Key.DaUtenteId, g.Key.AUtenteId, Totale = g.Sum(r => r.Importo) })
            .ToListAsync(ct);
        var dato = regolamenti.GroupBy(r => r.DaUtenteId).ToDictionary(g => g.Key, g => g.Sum(r => r.Totale));
        var ricevuto = regolamenti.GroupBy(r => r.AUtenteId).ToDictionary(g => g.Key, g => g.Sum(r => r.Totale));

        var membri = await MembriAttualiAsync(db, corrente.Id, ct);
        var coinvolti = pagato.Keys.Concat(dovuto.Keys).Concat(dato.Keys).Concat(ricevuto.Keys).ToHashSet();
        var nomi = await NomiAsync(db, coinvolti.Except(membri.Keys), ct);

        var saldi = membri.Keys.Order().Select(id => (Id: id, Ex: false))
            .Concat(coinvolti.Except(membri.Keys).OrderBy(id => id).Select(id => (Id: id, Ex: true)))
            .Select(p =>
            {
                var pag = pagato.GetValueOrDefault(p.Id);
                var dov = dovuto.GetValueOrDefault(p.Id);
                var dat = dato.GetValueOrDefault(p.Id);
                var ric = ricevuto.GetValueOrDefault(p.Id);
                return new SaldoMembroDto(
                    p.Id,
                    p.Ex ? nomi[p.Id] : membri[p.Id],
                    p.Ex,
                    pag,
                    dov,
                    dat,
                    ric,
                    pag - dov + dat - ric);
            })
            .Where(s => !s.ExMembro || s.Saldo != 0)
            .ToList();

        var perId = saldi.ToDictionary(s => s.UtenteId, s => s.Nome);
        var trasferimenti = CalcoloTrasferimenti
            .Calcola(saldi.Select(s => new SaldoUtente(s.UtenteId, s.Saldo)))
            .Select(t => new TrasferimentoDto(t.DaUtenteId, perId[t.DaUtenteId], t.AUtenteId, perId[t.AUtenteId], t.Importo))
            .ToList();

        return TypedResults.Ok(new SaldiRipartizioneDto(al, saldi, trasferimenti));
    }

    /// <summary>Uscite ripartite di un mese che una persona ha pagato o in cui ha una quota.</summary>
    private static async Task<Results<Ok<DettaglioRipartizioneDto>, ProblemHttpResult, ValidationProblem>> Dettaglio(
        CasaDbContext db,
        IAbitazioneCorrente corrente,
        TimeProvider timeProvider,
        int utenteId,
        int? anno,
        int? mese,
        CancellationToken ct)
    {
        var oggi = Calendario.OggiItalia(timeProvider);
        var a = anno ?? oggi.Year;
        var m = mese ?? oggi.Month;
        if (m is < 1 or > 12 || a is < 1900 or > 9999)
        {
            return Problemi.NonValido("mese", "Mese o anno non validi.");
        }
        if (!await Partecipanti.EPartecipanteAsync(db, corrente.Id, utenteId, ct))
        {
            return Problemi.NonTrovato("Persona non trovata in questa abitazione");
        }

        var inizio = new DateOnly(a, m, 1);
        var fine = inizio.AddMonths(1);
        var uscite = await db.Movimenti.AsNoTracking()
            .Where(x => x.Divisione != null && x.PagatoDaUtenteId != null && x.Data >= inizio && x.Data < fine)
            .Where(x => x.PagatoDaUtenteId == utenteId || x.Quote.Any(q => q.UtenteId == utenteId))
            .OrderByDescending(x => x.Data)
            .ThenByDescending(x => x.Id)
            .Select(x => new UscitaRipartitaDto(
                x.Id,
                x.Data,
                x.Importo,
                x.Categoria == null ? null : x.Categoria.Nome,
                x.Descrizione,
                x.PagatoDaUtenteId!.Value,
                x.PagatoDa!.NomeVisualizzato ?? x.PagatoDa.Email,
                x.Divisione!.Value,
                x.Quote.Where(q => q.UtenteId == utenteId).Sum(q => q.Importo)))
            .ToListAsync(ct);

        var nome = (await NomiAsync(db, [utenteId], ct))[utenteId];
        return TypedResults.Ok(new DettaglioRipartizioneDto(
            utenteId,
            nome,
            a,
            m,
            uscite,
            uscite.Where(u => u.PagatoDaUtenteId == utenteId).Sum(u => u.Importo),
            uscite.Sum(u => u.Quota)));
    }

    private static Task<Dictionary<int, string>> MembriAttualiAsync(CasaDbContext db, int abitazioneId, CancellationToken ct) =>
        db.MembriAbitazione.AsNoTracking()
            .Where(m => m.AbitazioneId == abitazioneId)
            .OrderBy(m => m.UtenteId)
            .Select(m => new { m.UtenteId, Nome = m.Utente.NomeVisualizzato ?? m.Utente.Email })
            .ToDictionaryAsync(m => m.UtenteId, m => m.Nome, ct);

    private static Task<Dictionary<int, string>> NomiAsync(CasaDbContext db, IEnumerable<int> utenti, CancellationToken ct)
    {
        var ids = utenti.ToList();
        return db.Utenti.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, Nome = u.NomeVisualizzato ?? u.Email })
            .ToDictionaryAsync(u => u.Id, u => u.Nome, ct);
    }
}

/// <summary>Chi è o è stato membro dell'abitazione ai fini della ripartizione.</summary>
public static class Partecipanti
{
    /// <summary>Membro attuale, oppure ex membro con pagamenti, quote o regolamenti nell'abitazione.</summary>
    public static async Task<bool> EPartecipanteAsync(CasaDbContext db, int abitazioneId, int utenteId, CancellationToken ct) =>
        await db.MembriAbitazione.AnyAsync(m => m.AbitazioneId == abitazioneId && m.UtenteId == utenteId, ct)
        || await db.Movimenti.AnyAsync(m => m.PagatoDaUtenteId == utenteId, ct)
        || await db.QuoteMovimenti.AnyAsync(q => q.UtenteId == utenteId, ct)
        || await db.Regolamenti.AnyAsync(r => r.DaUtenteId == utenteId || r.AUtenteId == utenteId, ct);
}
