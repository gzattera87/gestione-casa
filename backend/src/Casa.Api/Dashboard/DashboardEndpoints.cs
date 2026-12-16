using System.Globalization;
using Casa.Api.Abitazioni;
using Casa.Api.Comune;
using Casa.Domain;
using Casa.Domain.Contesto;
using Casa.Infrastructure;
using Casa.Infrastructure.Movimenti;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Dashboard;

/// <summary>
/// Statistiche di sola lettura dell'abitazione: spese per categoria e membro, entrate, costo utenze
/// per competenza, costo unitario delle bollette. Calcolate al volo, mai memorizzate.
/// </summary>
public sealed class DashboardEndpoints : IModuloAbitazione
{
    public const int AnnoMinimo = 2000;
    public const int AnnoMassimo = 2100;

    /// <summary>Ampiezza predefinita dell'intervallo del costo unitario, in mesi (mese corrente incluso).</summary>
    public const int MesiCostiUnitari = 24;

    public const string SenzaCategoria = "Senza categoria";

    private const string FormatoMese = "yyyy-MM";

    public void Map(RouteGroupBuilder abitazione)
    {
        var dashboard = abitazione.MapGroup("/dashboard").WithTags("Dashboard");

        dashboard.MapGet("/spese", Spese).WithName("GetDashboardSpese");
        dashboard.MapGet("/entrate", Entrate).WithName("GetDashboardEntrate");
        dashboard.MapGet("/utenze", Utenze).WithName("GetDashboardUtenze");
        dashboard.MapGet("/costi-unitari", CostiUnitari).WithName("GetDashboardCostiUnitari");
    }

    /// <summary>
    /// Uscite per mese e categoria secondo la data del movimento (criterio di cassa):
    /// una bolletta pagata conta nel mese del pagamento. Entrate e giroconti esclusi.
    /// </summary>
    private static async Task<Results<Ok<SpeseAnnoDto>, ValidationProblem>> Spese(
        CasaDbContext db,
        IAbitazioneCorrente abitazione,
        TimeProvider timeProvider,
        int? anno,
        CancellationToken ct)
    {
        if (!AnnoValido(anno, timeProvider, out var a))
        {
            return AnnoNonValido();
        }

        var uscite = db.Movimenti.Where(m => m.Tipo == TipoMovimento.Uscita);
        var (mesi, categorie) = await AggregaPerMeseCategoriaAsync(db, uscite, a, ct);
        var membri = await SpesaPerMembroAsync(db, abitazione.Id, a, ct);

        return TypedResults.Ok(new SpeseAnnoDto(
            a,
            mesi,
            mesi.Sum(m => m.Totale),
            mesi.Sum(m => m.TotaleAnnoPrecedente),
            categorie,
            membri));
    }

    /// <summary>
    /// Entrate sue e condivise dell'utente corrente (vedi <see cref="VisibilitaEntrate"/>) per mese e
    /// categoria secondo la data del movimento. Uscite e giroconti esclusi.
    /// </summary>
    private static async Task<Results<Ok<EntrateAnnoDto>, ValidationProblem>> Entrate(
        CasaDbContext db,
        IUtenteCorrente utenteCorrente,
        TimeProvider timeProvider,
        int? anno,
        CancellationToken ct)
    {
        if (!AnnoValido(anno, timeProvider, out var a))
        {
            return AnnoNonValido();
        }

        var entrate = db.Movimenti
            .Where(m => m.Tipo == TipoMovimento.Entrata)
            .Where(VisibilitaEntrate.Visibile(utenteCorrente.Id));
        var (mesi, categorie) = await AggregaPerMeseCategoriaAsync(db, entrate, a, ct);

        return TypedResults.Ok(new EntrateAnnoDto(
            a,
            mesi,
            mesi.Sum(m => m.Totale),
            mesi.Sum(m => m.TotaleAnnoPrecedente),
            categorie));
    }

    /// <summary>
    /// I 12 mesi dell'anno (con il totale dello stesso mese dell'anno precedente) e le categorie con
    /// importi nell'anno, anche disattivate, dei movimenti indicati.
    /// </summary>
    private static async Task<(List<MeseSpesaDto> Mesi, List<CategoriaRiepilogoDto> Categorie)> AggregaPerMeseCategoriaAsync(
        CasaDbContext db, IQueryable<Movimento> movimenti, int a, CancellationToken ct)
    {
        var inizio = new DateOnly(a - 1, 1, 1);
        var fine = new DateOnly(a + 1, 1, 1);

        // Un'unica aggregazione su due anni: (anno, mese, categoria) → somma.
        var righe = await movimenti
            .Where(m => m.Data >= inizio && m.Data < fine)
            .GroupBy(m => new { m.Data.Year, m.Data.Month, m.CategoriaId })
            .Select(g => new { g.Key.Year, g.Key.Month, g.Key.CategoriaId, Importo = g.Sum(m => m.Importo) })
            .ToListAsync(ct);

        var anno0 = righe.Where(r => r.Year == a).ToList();
        var mesi = Enumerable.Range(1, 12)
            .Select(mese =>
            {
                var delMese = anno0.Where(r => r.Month == mese && r.CategoriaId is not null).ToList();
                return new MeseSpesaDto(
                    mese,
                    anno0.Where(r => r.Month == mese).Sum(r => r.Importo),
                    righe.Where(r => r.Year == a - 1 && r.Month == mese).Sum(r => r.Importo),
                    delMese
                        .OrderByDescending(r => r.Importo)
                        .Select(r => new ImportoCategoriaDto(r.CategoriaId!.Value, r.Importo))
                        .ToList());
            })
            .ToList();

        var totaliCategoria = anno0
            .Where(r => r.CategoriaId is not null)
            .GroupBy(r => r.CategoriaId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.Importo));
        var idCategorie = totaliCategoria.Keys.ToList();
        var categorie = (await db.Categorie.AsNoTracking()
                .Where(c => idCategorie.Contains(c.Id))
                .Select(c => new { c.Id, c.Nome, c.Colore, c.Icona, c.Attiva })
                .ToListAsync(ct))
            .Select(c => new CategoriaRiepilogoDto(c.Id, c.Nome, c.Colore, c.Icona, c.Attiva, totaliCategoria[c.Id]))
            .OrderByDescending(c => c.Totale)
            .ThenBy(c => c.Nome)
            .ToList();

        return (mesi, categorie);
    }

    /// <summary>Uscite dell'anno per membro che le ha registrate, anche ex membri.</summary>
    private static async Task<List<SpesaMembroDto>> SpesaPerMembroAsync(CasaDbContext db, int abitazioneId, int anno, CancellationToken ct)
    {
        var inizio = new DateOnly(anno, 1, 1);
        var fine = new DateOnly(anno + 1, 1, 1);

        var totali = await db.Movimenti.AsNoTracking()
            .Where(m => m.Tipo == TipoMovimento.Uscita && m.Data >= inizio && m.Data < fine)
            .GroupBy(m => m.CreatoDaUtenteId)
            .Select(g => new { UtenteId = g.Key, Totale = g.Sum(m => m.Importo) })
            .ToListAsync(ct);

        var idUtenti = totali.Select(t => t.UtenteId).ToList();
        var utenti = await db.Utenti.AsNoTracking()
            .Where(u => idUtenti.Contains(u.Id))
            .Select(u => new
            {
                u.Id,
                Nome = u.NomeVisualizzato ?? u.Email,
                Membro = db.MembriAbitazione.Any(ma => ma.AbitazioneId == abitazioneId && ma.UtenteId == u.Id),
            })
            .ToDictionaryAsync(u => u.Id, ct);

        return totali
            .Select(t => new SpesaMembroDto(t.UtenteId, utenti[t.UtenteId].Nome, utenti[t.UtenteId].Membro, t.Totale))
            .OrderByDescending(m => m.Totale)
            .ThenBy(m => m.Nome)
            .ToList();
    }

    /// <summary>
    /// Bollette (pagate o no) ripartite sui mesi di competenza con <see cref="RipartizioneMensile"/>.
    /// I conguagli a credito riducono il costo dei mesi interessati.
    /// </summary>
    private static async Task<Results<Ok<UtenzeAnnoDto>, ValidationProblem>> Utenze(
        CasaDbContext db,
        TimeProvider timeProvider,
        int? anno,
        CancellationToken ct)
    {
        if (!AnnoValido(anno, timeProvider, out var a))
        {
            return AnnoNonValido();
        }

        var inizio = new DateOnly(a - 1, 1, 1);
        var fine = new DateOnly(a, 12, 31);
        var bollette = await db.Bollette.AsNoTracking()
            .Where(b => b.PeriodoAl >= inizio && b.PeriodoDal <= fine)
            .Select(b => new { b.UtenzaId, b.PeriodoDal, b.PeriodoAl, b.Importo, b.Conguaglio, b.QuotaConguaglio })
            .ToListAsync(ct);

        // La ripartizione proporzionale ai giorni resta nella funzione di dominio già testata:
        // la somma delle quote coincide sempre con l'importo della bolletta.
        var quote = bollette
            .SelectMany(b => RipartizioneMensile.Calcola(b.PeriodoDal, b.PeriodoAl, b.Importo)
                .Where(q => q.Anno == a || q.Anno == a - 1)
                .Select(q => new { b.UtenzaId, q.Anno, q.Mese, q.Importo }))
            .ToList();

        var anno0 = quote.Where(q => q.Anno == a).ToList();
        var mesi = Enumerable.Range(1, 12)
            .Select(mese => new MeseUtenzeDto(
                mese,
                anno0.Where(q => q.Mese == mese).Sum(q => q.Importo),
                quote.Where(q => q.Anno == a - 1 && q.Mese == mese).Sum(q => q.Importo),
                anno0.Where(q => q.Mese == mese)
                    .GroupBy(q => q.UtenzaId)
                    .Select(g => new ImportoUtenzaDto(g.Key, g.Sum(q => q.Importo)))
                    .OrderByDescending(u => u.Importo)
                    .ToList()))
            .ToList();

        var totaliUtenza = anno0.GroupBy(q => q.UtenzaId).ToDictionary(g => g.Key, g => g.Sum(q => q.Importo));
        var idUtenze = totaliUtenza.Keys.ToList();
        var utenze = (await db.Utenze.AsNoTracking()
                .Where(u => idUtenze.Contains(u.Id))
                .Select(u => new { u.Id, u.Nome, u.Tipo, u.Attiva, u.CategoriaUtenzaId })
                .ToListAsync(ct))
            .Select(u => new UtenzaRiepilogoDto(u.Id, u.Nome, u.Tipo, u.Attiva, totaliUtenza[u.Id], u.CategoriaUtenzaId))
            .OrderByDescending(u => u.Totale)
            .ThenBy(u => u.Nome)
            .ToList();

        // Conguagli: la quota indicata (o l'intera bolletta) ripartita sullo stesso periodo.
        var conguagli = bollette
            .Where(b => b.Conguaglio)
            .SelectMany(b => RipartizioneMensile.Calcola(b.PeriodoDal, b.PeriodoAl, b.QuotaConguaglio ?? b.Importo)
                .Where(q => q.Anno == a || q.Anno == a - 1)
                .Select(q => (b.UtenzaId, q.Anno, q.Importo)))
            .ToList();
        var categorie = await CategorieUtenzaAsync(
            db, a, quote.Select(q => (q.UtenzaId, q.Anno, q.Mese, q.Importo)).ToList(), conguagli, ct);

        return TypedResults.Ok(new UtenzeAnnoDto(
            a,
            mesi,
            mesi.Sum(m => m.Totale),
            mesi.Sum(m => m.TotaleAnnoPrecedente),
            utenze,
            categorie));
    }

    /// <summary>
    /// Le quote raggruppate per categoria dell'utenza: la loro somma coincide con il totale utenze
    /// dei due anni.
    /// </summary>
    private static async Task<List<CategoriaUtenzaRiepilogoDto>> CategorieUtenzaAsync(
        CasaDbContext db,
        int anno,
        List<(int UtenzaId, int Anno, int Mese, decimal Importo)> quote,
        List<(int UtenzaId, int Anno, decimal Importo)> conguagli,
        CancellationToken ct)
    {
        var idUtenze = quote.Select(q => q.UtenzaId).Distinct().ToList();
        var categoriaDi = await db.Utenze.AsNoTracking()
            .Where(u => idUtenze.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.CategoriaUtenzaId, ct);
        var nomi = await db.CategorieUtenza.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Nome, ct);

        return quote
            .GroupBy(q => categoriaDi[q.UtenzaId])
            .Select(g =>
            {
                var mesi = Enumerable.Range(1, 12)
                    .Select(mese => new MeseCategoriaUtenzaDto(
                        mese,
                        g.Where(q => q.Anno == anno && q.Mese == mese).Sum(q => q.Importo),
                        g.Where(q => q.Anno == anno - 1 && q.Mese == mese).Sum(q => q.Importo)))
                    .ToList();
                var proprie = conguagli.Where(c => categoriaDi[c.UtenzaId] == g.Key).ToList();
                return new CategoriaUtenzaRiepilogoDto(
                    g.Key,
                    g.Key is { } id ? nomi[id] : SenzaCategoria,
                    mesi.Sum(m => m.Totale),
                    mesi.Sum(m => m.TotaleAnnoPrecedente),
                    proprie.Where(c => c.Anno == anno).Sum(c => c.Importo),
                    proprie.Where(c => c.Anno == anno - 1).Sum(c => c.Importo),
                    mesi);
            })
            .OrderBy(c => c.Id is null)
            .ThenByDescending(c => c.Totale)
            .ThenBy(c => c.Nome)
            .ToList();
    }

    /// <summary>
    /// Un punto per bolletta con consumo e importo positivi, per utenza con unità di misura,
    /// il cui periodo termina nell'intervallo [dal, al] (mesi yyyy-MM, estremi inclusi).
    /// </summary>
    private static async Task<Results<Ok<CostiUnitariDto>, ValidationProblem>> CostiUnitari(
        CasaDbContext db,
        TimeProvider timeProvider,
        string? dal,
        string? al,
        CancellationToken ct)
    {
        var oggi = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        DateOnly meseAl;
        if (al is null)
        {
            meseAl = new DateOnly(oggi.Year, oggi.Month, 1);
        }
        else if (!ProvaMese(al, out meseAl))
        {
            return Problemi.NonValido("al", "Mese non valido: usare il formato yyyy-MM.");
        }

        DateOnly meseDal;
        if (dal is null)
        {
            meseDal = meseAl.AddMonths(-(MesiCostiUnitari - 1));
        }
        else if (!ProvaMese(dal, out meseDal))
        {
            return Problemi.NonValido("dal", "Mese non valido: usare il formato yyyy-MM.");
        }

        if (meseDal > meseAl)
        {
            return Problemi.NonValido("dal", "L'inizio dell'intervallo segue la fine.");
        }

        var fine = meseAl.AddMonths(1);
        var punti = await db.Bollette.AsNoTracking()
            .Where(b => b.PeriodoAl >= meseDal && b.PeriodoAl < fine
                && b.Consumo > 0 && b.Importo > 0
                && b.Utenza.UnitaMisura != UnitaMisura.Nessuna)
            .OrderBy(b => b.UtenzaId)
            .ThenBy(b => b.PeriodoDal)
            .ThenBy(b => b.Id)
            .Select(b => new
            {
                b.Id,
                b.UtenzaId,
                UtenzaNome = b.Utenza.Nome,
                UtenzaTipo = b.Utenza.Tipo,
                b.Utenza.UnitaMisura,
                b.Utenza.CategoriaUtenzaId,
                b.PeriodoDal,
                b.PeriodoAl,
                Consumo = b.Consumo!.Value,
                b.Importo,
            })
            .ToListAsync(ct);

        var serie = punti
            .GroupBy(p => new { p.UtenzaId, p.UtenzaNome, p.UtenzaTipo, p.UnitaMisura, p.CategoriaUtenzaId })
            .Select(g => new SerieCostoUnitarioDto(
                g.Key.UtenzaId,
                g.Key.UtenzaNome,
                g.Key.UtenzaTipo,
                g.Key.UnitaMisura,
                g.Select(p => new PuntoCostoUnitarioDto(
                        p.Id,
                        p.PeriodoDal,
                        p.PeriodoAl,
                        p.Consumo,
                        p.Importo,
                        Bolletta.CalcolaCostoUnitario(p.Importo, p.Consumo)!.Value))
                    .ToList(),
                g.Key.CategoriaUtenzaId))
            .OrderBy(s => s.UnitaMisura)
            .ThenBy(s => s.Nome)
            .ToList();

        return TypedResults.Ok(new CostiUnitariDto(
            meseDal.ToString(FormatoMese, CultureInfo.InvariantCulture),
            meseAl.ToString(FormatoMese, CultureInfo.InvariantCulture),
            serie));
    }

    private static bool AnnoValido(int? anno, TimeProvider timeProvider, out int valore)
    {
        valore = anno ?? timeProvider.GetUtcNow().Year;
        return valore is >= AnnoMinimo and <= AnnoMassimo;
    }

    private static ValidationProblem AnnoNonValido() =>
        Problemi.NonValido("anno", $"L'anno deve essere compreso tra {AnnoMinimo} e {AnnoMassimo}.");

    private static bool ProvaMese(string testo, out DateOnly mese) =>
        DateOnly.TryParseExact(testo, FormatoMese, CultureInfo.InvariantCulture, DateTimeStyles.None, out mese)
        && mese.Year is >= AnnoMinimo and <= AnnoMassimo;
}
