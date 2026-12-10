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

public sealed record IntestatarioDto(int UtenteId, string Nome);

public sealed record ModalitaCollegataDto(int Id, string Nome, TipoModalita Tipo, bool Attiva);

public sealed record ContoDto(
    int Id,
    string Nome,
    string? Istituto,
    List<IntestatarioDto> Intestatari,
    decimal SaldoIniziale,
    DateOnly? DataSaldoIniziale,
    string? Icona,
    short Ordine,
    bool Attivo,
    List<ModalitaCollegataDto> Modalita);

/// <summary>
/// Body di creazione e modifica. In modifica gli intestatari sono sostituiti dall'elenco ricevuto;
/// <c>Ordine</c> nullo in creazione = in fondo; <c>Attivo</c> si usa solo in modifica (riattivazione).
/// </summary>
public sealed record ContoRichiesta(
    string Nome,
    string? Istituto = null,
    List<int>? IntestatariUtenteIds = null,
    decimal SaldoIniziale = 0,
    DateOnly? DataSaldoIniziale = null,
    string? Icona = null,
    short? Ordine = null,
    bool? Attivo = null);

public sealed record SaldoContoDto(int Id, string Nome, List<IntestatarioDto> Intestatari, decimal Saldo);

public sealed record SaldiContiDto(List<SaldoContoDto> Conti, decimal Totale);

public sealed class ContoRichiestaValidator : AbstractValidator<ContoRichiesta>
{
    public ContoRichiestaValidator()
    {
        RuleFor(r => r.Nome)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Il nome è obbligatorio.")
            .Must(n => n is null || n.Trim().Length <= Conto.LunghezzaNome)
            .WithMessage($"Il nome ha al massimo {Conto.LunghezzaNome} caratteri.");
        RuleFor(r => r.Istituto).MaximumLength(Conto.LunghezzaIstituto);
        RuleFor(r => r.Icona).NomeIcona(Conto.LunghezzaIcona);
        RuleFor(r => r.SaldoIniziale)
            .PrecisionScale(12, 2, ignoreTrailingZeros: true)
            .WithMessage("Il saldo iniziale ha al massimo 10 cifre intere e 2 decimali.");
        RuleFor(r => r.Ordine).GreaterThanOrEqualTo((short)0).When(r => r.Ordine is not null);
        RuleFor(r => r.IntestatariUtenteIds)
            .Must(ids => ids!.Distinct().Count() == ids!.Count)
            .WithMessage("Ogni intestatario può comparire una sola volta.")
            .When(r => r.IntestatariUtenteIds is not null);
    }
}

/// <summary>
/// Anagrafica dei conti dell'abitazione (/conti). Da non confondere con i "conti tra membri"
/// della ripartizione (<see cref="Casa.Api.Ripartizione.ContiEndpoints"/>).
/// </summary>
public sealed class ContiEndpoints : IModuloAbitazione
{
    public void Map(RouteGroupBuilder abitazione)
    {
        var conti = abitazione.MapGroup("/conti").WithTags("Conti");

        conti.MapGet("/", Elenco).WithName("GetConti");
        conti.MapGet("/saldi", Saldi).WithName("GetSaldiConti");
        conti.MapGet("/{id:int}", Dettaglio).WithName("GetConto");
        conti.MapPost("/", Crea).Valida<ContoRichiesta>();
        conti.MapPut("/{id:int}", Modifica).Valida<ContoRichiesta>();
        conti.MapDelete("/{id:int}", Elimina);
        conti.MapPut("/ordine", Riordina).Valida<List<VoceOrdine>>();
    }

    private static async Task<Ok<List<ContoDto>>> Elenco(CasaDbContext db, bool? includiInattivi, CancellationToken ct)
    {
        var query = db.Conti.AsNoTracking();
        if (includiInattivi != true)
        {
            query = query.Where(c => c.Attivo);
        }

        var elenco = await query.OrderBy(c => c.Ordine).ThenBy(c => c.Nome).Select(Proiezione).ToListAsync(ct);
        return TypedResults.Ok(elenco);
    }

    private static async Task<Results<Ok<ContoDto>, ProblemHttpResult>> Dettaglio(
        CasaDbContext db, int id, CancellationToken ct)
    {
        var dto = await CaricaDtoAsync(db, id, ct);
        return dto is null ? NonTrovato() : TypedResults.Ok(dto);
    }

    private static async Task<Results<Created<ContoDto>, ProblemHttpResult, ValidationProblem>> Crea(
        CasaDbContext db, IAbitazioneCorrente abitazioneCorrente, int abitazioneId, ContoRichiesta richiesta,
        CancellationToken ct)
    {
        var intestatari = richiesta.IntestatariUtenteIds ?? [];
        if (await VerificaIntestatariAsync(db, abitazioneCorrente.Id, intestatari, giaPresenti: new HashSet<int>(), ct) is { } errore)
        {
            return errore;
        }

        var nome = richiesta.Nome.Trim();
        if (await NomeEsistenteAsync(db, nome, escludiId: null, ct))
        {
            return NomeDuplicato(nome);
        }

        var conto = new Conto { Nome = nome };
        Applica(conto, richiesta);
        conto.Ordine = richiesta.Ordine ?? await ProssimoOrdineAsync(db, ct);
        conto.Intestatari.AddRange(intestatari.Select(utenteId => new IntestatarioConto { UtenteId = utenteId }));
        db.Conti.Add(conto);

        if (!await SalvaAsync(db, ct))
        {
            return NomeDuplicato(nome);
        }

        var dto = (await CaricaDtoAsync(db, conto.Id, ct))!;
        return TypedResults.Created($"/api/v1/abitazioni/{abitazioneId}/conti/{conto.Id}", dto);
    }

    private static async Task<Results<Ok<ContoDto>, ProblemHttpResult, ValidationProblem>> Modifica(
        CasaDbContext db, IAbitazioneCorrente abitazioneCorrente, int id, ContoRichiesta richiesta, CancellationToken ct)
    {
        var conto = await db.Conti.Include(c => c.Intestatari).SingleOrDefaultAsync(c => c.Id == id, ct);
        if (conto is null)
        {
            return NonTrovato();
        }

        var intestatari = richiesta.IntestatariUtenteIds ?? [];
        var giaPresenti = conto.Intestatari.Select(i => i.UtenteId).ToHashSet();
        if (await VerificaIntestatariAsync(db, abitazioneCorrente.Id, intestatari, giaPresenti, ct) is { } errore)
        {
            return errore;
        }

        var nome = richiesta.Nome.Trim();
        if (await NomeEsistenteAsync(db, nome, escludiId: id, ct))
        {
            return NomeDuplicato(nome);
        }

        conto.Nome = nome;
        Applica(conto, richiesta);
        conto.Ordine = richiesta.Ordine ?? conto.Ordine;
        conto.Attivo = richiesta.Attivo ?? conto.Attivo;

        // Sostituzione degli intestatari: si tolgono i mancanti e si aggiungono i nuovi (UNIQUE ContoId, UtenteId).
        conto.Intestatari.RemoveAll(i => !intestatari.Contains(i.UtenteId));
        conto.Intestatari.AddRange(intestatari
            .Where(utenteId => !giaPresenti.Contains(utenteId))
            .Select(utenteId => new IntestatarioConto { AbitazioneId = conto.AbitazioneId, UtenteId = utenteId }));

        if (!await SalvaAsync(db, ct))
        {
            return NomeDuplicato(nome);
        }

        return TypedResults.Ok((await CaricaDtoAsync(db, id, ct))!);
    }

    /// <summary>Cancella il conto (con i suoi intestatari) se nessuna modalità vi è collegata, altrimenti lo disattiva.</summary>
    private static async Task<Results<NoContent, ProblemHttpResult>> Elimina(
        CasaDbContext db, IUsoAnagrafiche uso, int id, CancellationToken ct)
    {
        var conto = await db.Conti.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (conto is null)
        {
            return NonTrovato();
        }

        if (await uso.ContoUsatoAsync(id, ct))
        {
            conto.Attivo = false;
        }
        else
        {
            db.Conti.Remove(conto);
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ValidationProblem>> Riordina(
        CasaDbContext db, List<VoceOrdine> voci, CancellationToken ct)
    {
        var ids = voci.Select(v => v.Id).ToList();
        var conti = await db.Conti.Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);
        if (conti.Count != ids.Count)
        {
            return Problemi.NonValido("id", "Uno o più conti non appartengono all'abitazione.");
        }

        foreach (var voce in voci)
        {
            conti[voce.Id].Ordine = voce.Ordine;
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// Saldo di ogni conto attivo = saldo iniziale + movimenti delle modalità collegate dalla data del saldo
    /// iniziale in poi: entrate +, uscite e giroconti in uscita −, giroconti in ingresso +. Calcolato in
    /// un'unica query e mai memorizzato. Origine e destinazione sono due termini separati, così un giroconto
    /// tra due modalità dello stesso conto vale +x −x = 0.
    /// </summary>
    private static async Task<Ok<SaldiContiDto>> Saldi(CasaDbContext db, CancellationToken ct)
    {
        var saldi = await db.Conti.AsNoTracking()
            .Where(c => c.Attivo)
            .OrderBy(c => c.Ordine)
            .ThenBy(c => c.Nome)
            .Select(c => new SaldoContoDto(
                c.Id,
                c.Nome,
                c.Intestatari
                    .OrderBy(i => i.Id)
                    .Select(i => new IntestatarioDto(i.UtenteId, i.Utente.NomeVisualizzato ?? i.Utente.Email))
                    .ToList(),
                c.SaldoIniziale
                    + db.Movimenti
                        .Where(mv => mv.ModalitaPagamento.ContoId == c.Id
                            && (c.DataSaldoIniziale == null || mv.Data >= c.DataSaldoIniziale))
                        .Sum(mv => mv.Tipo == TipoMovimento.Entrata ? mv.Importo : -mv.Importo)
                    + db.Movimenti
                        .Where(mv => mv.Tipo == TipoMovimento.Giroconto
                            && mv.ModalitaDestinazione!.ContoId == c.Id
                            && (c.DataSaldoIniziale == null || mv.Data >= c.DataSaldoIniziale))
                        .Sum(mv => mv.Importo)))
            .ToListAsync(ct);

        return TypedResults.Ok(new SaldiContiDto(saldi, saldi.Sum(s => s.Saldo)));
    }

    /// <summary>
    /// Ogni intestatario è un membro attuale dell'abitazione oppure, in modifica, già intestatario del
    /// conto (un ex membro resta intestatario). Null se va bene.
    /// </summary>
    private static async Task<ValidationProblem?> VerificaIntestatariAsync(
        CasaDbContext db, int abitazioneId, List<int> intestatari, IReadOnlySet<int> giaPresenti, CancellationToken ct)
    {
        var daVerificare = intestatari.Where(id => !giaPresenti.Contains(id)).Distinct().ToList();
        if (daVerificare.Count == 0)
        {
            return null;
        }

        var membri = await db.MembriAbitazione.AsNoTracking()
            .CountAsync(m => m.AbitazioneId == abitazioneId && daVerificare.Contains(m.UtenteId), ct);
        return membri == daVerificare.Count
            ? null
            : Problemi.NonValido("intestatariUtenteIds", "Gli intestatari devono essere membri dell'abitazione.");
    }

    private static void Applica(Conto conto, ContoRichiesta richiesta)
    {
        conto.Istituto = string.IsNullOrWhiteSpace(richiesta.Istituto) ? null : richiesta.Istituto.Trim();
        conto.SaldoIniziale = richiesta.SaldoIniziale;
        conto.DataSaldoIniziale = richiesta.DataSaldoIniziale;
        conto.Icona = richiesta.Icona;
    }

    private static Task<bool> NomeEsistenteAsync(CasaDbContext db, string nome, int? escludiId, CancellationToken ct)
    {
        var nomeMinuscolo = nome.ToLower();
        return db.Conti.AnyAsync(c => c.Nome.ToLower() == nomeMinuscolo && c.Id != escludiId, ct);
    }

    private static async Task<short> ProssimoOrdineAsync(CasaDbContext db, CancellationToken ct)
    {
        var massimo = await db.Conti.MaxAsync(c => (short?)c.Ordine, ct);
        return massimo is null ? (short)0 : (short)Math.Min(massimo.Value + 1, short.MaxValue);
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

    private static Task<ContoDto?> CaricaDtoAsync(CasaDbContext db, int id, CancellationToken ct) =>
        db.Conti.AsNoTracking().Where(c => c.Id == id).Select(Proiezione).SingleOrDefaultAsync(ct);

    private static readonly System.Linq.Expressions.Expression<Func<Conto, ContoDto>> Proiezione =
        c => new ContoDto(
            c.Id,
            c.Nome,
            c.Istituto,
            c.Intestatari
                .OrderBy(i => i.Id)
                .Select(i => new IntestatarioDto(i.UtenteId, i.Utente.NomeVisualizzato ?? i.Utente.Email))
                .ToList(),
            c.SaldoIniziale,
            c.DataSaldoIniziale,
            c.Icona,
            c.Ordine,
            c.Attivo,
            c.Modalita
                .OrderBy(m => m.Ordine)
                .ThenBy(m => m.Nome)
                .Select(m => new ModalitaCollegataDto(m.Id, m.Nome, m.Tipo, m.Attiva))
                .ToList());

    private static ProblemHttpResult NonTrovato() => Problemi.NonTrovato("Conto non trovato");

    private static ProblemHttpResult NomeDuplicato(string nome) =>
        Problemi.Conflitto($"Esiste già un conto \"{nome}\".");
}
