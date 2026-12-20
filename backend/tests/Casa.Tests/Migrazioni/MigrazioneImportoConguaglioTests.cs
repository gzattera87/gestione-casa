using Casa.Domain;
using Casa.Infrastructure;
using Casa.Infrastructure.Contesto;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Casa.Tests.Migrazioni;

// bollette — Ricalcolo dei movimenti già registrati: la migrazione RicalcolaImportoConguaglio sottrae la
// quota di conguaglio dai movimenti delle bollette pagate e riscala le quote di ripartizione.
[Collection(DatabaseCollection.Nome)]
public sealed class MigrazioneImportoConguaglioTests(DatabaseFixture database) : IAsyncLifetime
{
    private const string Precedente = "20261216130809_AddCategorieUtenza";

    private readonly string _connectionString = database.ConnectionStringPer("migrazione_importo_conguaglio");
    private readonly AbitazioneCorrente _corrente = new();
    private int _anna;
    private int _mario;
    private int _luca;

    // Movimenti di bolletta pagata (la quota di conguaglio è nel nome), per scenario.
    private int _conQuota;
    private int _centesimi;
    private int _quotaTroppoAlta;
    private int _nonPagata;
    private int _nonDiBolletta;
    private int _creditoConQuota;
    private int _mare;

    private CasaDbContext NuovoContext() =>
        new(new DbContextOptionsBuilder<CasaDbContext>().UseNpgsql(_connectionString).Options,
            _corrente, TimeProvider.System);

    /// <summary>"importo | utente:quota, …": le liste non si confrontano per valore nelle tuple.</summary>
    private static string Testo(decimal importo, params (int UtenteId, decimal Importo)[] quote) =>
        string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{importo:0.00} | {string.Join(", ", quote.OrderBy(q => q.UtenteId).Select(q => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{q.UtenteId}:{q.Importo:0.00}")))}");

    /// <summary>
    /// Database alla migrazione precedente: le tabelle hanno le stesse colonne del modello attuale
    /// (la migrazione cambia solo dati), quindi le righe si inseriscono con EF.
    /// </summary>
    public async Task InitializeAsync()
    {
        await using (var db = NuovoContext())
        {
            await db.Database.EnsureDeletedAsync();
            await db.GetService<IMigrator>().MigrateAsync(Precedente);
            var utenti = new[]
            {
                new Utente { FirebaseUid = "uid-anna", Email = "anna@example.com" },
                new Utente { FirebaseUid = "uid-mario", Email = "mario@example.com" },
                new Utente { FirebaseUid = "uid-luca", Email = "luca@example.com" },
            };
            db.Utenti.AddRange(utenti);
            await db.SaveChangesAsync();
            (_anna, _mario, _luca) = (utenti[0].Id, utenti[1].Id, utenti[2].Id);
        }

        var milano = await NuovaAbitazioneAsync("Casa Milano");
        var mare = await NuovaAbitazioneAsync("Casa al mare");

        await using (var db = ContextDi(milano))
        {
            var (utenza, categoria, modalita) = await AnagraficheAsync(db);
            _conQuota = await BollettaAsync(db, utenza, categoria, modalita, 300m, 120m, 300m, (_anna, 200m), (_mario, 100m));
            _centesimi = await BollettaAsync(
                db, utenza, categoria, modalita, 100m, 33.33m, 100m, (_anna, 33.34m), (_mario, 33.33m), (_luca, 33.33m));
            _quotaTroppoAlta = await BollettaAsync(db, utenza, categoria, modalita, 100m, 120m, 100m, (_anna, 50m), (_mario, 50m));
            _nonPagata = await BollettaAsync(db, utenza, categoria, modalita, 300m, 120m, null);
            _creditoConQuota = await BollettaAsync(db, utenza, categoria, modalita, -20m, -5m, 20m, (_anna, 20m));

            var movimento = Movimento(categoria, modalita, 300m, (_anna, 200m), (_mario, 100m));
            db.Movimenti.Add(movimento);
            await db.SaveChangesAsync();
            _nonDiBolletta = movimento.Id;
        }

        await using (var db = ContextDi(mare))
        {
            var (utenza, categoria, modalita) = await AnagraficheAsync(db);
            _mare = await BollettaAsync(db, utenza, categoria, modalita, 200m, 50m, 200m, (_anna, 120m), (_mario, 80m));
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<int> NuovaAbitazioneAsync(string nome)
    {
        await using var db = NuovoContext();
        var abitazione = new Abitazione { Nome = nome };
        db.Abitazioni.Add(abitazione);
        await db.SaveChangesAsync();
        return abitazione.Id;
    }

    private CasaDbContext ContextDi(int abitazioneId)
    {
        _corrente.Imposta(abitazioneId, RuoloAbitazione.Amministratore);
        return NuovoContext();
    }

    private async Task<(Utenza, Categoria, ModalitaPagamento)> AnagraficheAsync(CasaDbContext db)
    {
        var utenza = new Utenza { Nome = "Gas", Tipo = TipoUtenza.Gas };
        var categoria = new Categoria { Nome = "Utenze", Tipo = TipoMovimento.Uscita };
        var modalita = new ModalitaPagamento { Nome = "Conto", Tipo = TipoModalita.Conto };
        db.AddRange(utenza, categoria, modalita);
        await db.SaveChangesAsync();
        return (utenza, categoria, modalita);
    }

    private Movimento Movimento(Categoria categoria, ModalitaPagamento modalita, decimal importo, params (int, decimal)[] quote) => new()
    {
        Tipo = TipoMovimento.Uscita,
        Data = new DateOnly(2027, 1, 18),
        Importo = importo,
        CategoriaId = categoria.Id,
        ModalitaPagamentoId = modalita.Id,
        CreatoDaUtenteId = _anna,
        Quote = [.. quote.Select(q => new QuotaMovimento { UtenteId = q.Item1, Importo = q.Item2 })],
    };

    /// <summary>Bolletta con quota di conguaglio; pagata (movimento di <paramref name="movimento"/>) se indicato. Restituisce l'id del movimento, o della bolletta se non pagata.</summary>
    private async Task<int> BollettaAsync(
        CasaDbContext db, Utenza utenza, Categoria categoria, ModalitaPagamento modalita,
        decimal importo, decimal quota, decimal? movimento, params (int, decimal)[] quote)
    {
        var bolletta = new Bolletta
        {
            UtenzaId = utenza.Id,
            PeriodoDal = new DateOnly(2026, 11, 1),
            PeriodoAl = new DateOnly(2026, 12, 31),
            Importo = importo,
            DataScadenza = new DateOnly(2027, 1, 20),
            CreatoDaUtenteId = _anna,
        };
        bolletta.ImpostaConguaglio(true, quota);
        if (movimento is { } m)
        {
            bolletta.Movimento = Movimento(categoria, modalita, m, quote);
            bolletta.DataPagamento = new DateOnly(2027, 1, 18);
        }
        db.Bollette.Add(bolletta);
        await db.SaveChangesAsync();
        return bolletta.MovimentoId ?? bolletta.Id;
    }

    private async Task<string> LeggiAsync(int abitazioneId, int movimentoId)
    {
        await using var db = ContextDi(abitazioneId);
        var movimento = await db.Movimenti.AsNoTracking().Include(m => m.Quote).SingleAsync(m => m.Id == movimentoId);
        return Testo(movimento.Importo, [.. movimento.Quote.Select(q => (q.UtenteId, q.Importo))]);
    }

    private async Task<int> AbitazioneDi(int bollettaOMovimento)
    {
        await using var db = NuovoContext();
        return (await db.Database.SqlQuery<int>($"""
            SELECT "AbitazioneId" AS "Value" FROM "Movimento" WHERE "Id" = {bollettaOMovimento}
            """).ToListAsync()).Single();
    }

    private async Task<string> MovimentoAsync(int movimentoId) =>
        await LeggiAsync(await AbitazioneDi(movimentoId), movimentoId);

    [Fact]
    public async Task Migrazione_sottrae_la_quota_e_riscala_le_quote_in_proporzione()
    {
        await using (var db = NuovoContext())
        {
            await db.Database.MigrateAsync();
        }

        Assert.Equal(Testo(180m, (_anna, 120m), (_mario, 60m)), await MovimentoAsync(_conQuota));
        Assert.Equal(Testo(150m, (_anna, 90m), (_mario, 60m)), await MovimentoAsync(_mare));
    }

    [Fact]
    public async Task Centesimi_residui_vanno_al_resto_maggiore()
    {
        await using (var db = NuovoContext())
        {
            await db.Database.MigrateAsync();
        }

        // 100 € con quota 33,33 → 66,67 €: 33,34 / 33,33 / 33,33 diventano 22,23 / 22,22 / 22,22.
        Assert.Equal(Testo(66.67m, (_anna, 22.23m), (_mario, 22.22m), (_luca, 22.22m)), await MovimentoAsync(_centesimi));
    }

    [Fact]
    public async Task Quota_non_valida_credito_non_pagate_e_movimenti_di_altro_tipo_restano_invariati()
    {
        await using (var db = NuovoContext())
        {
            await db.Database.MigrateAsync();
        }

        Assert.Equal(Testo(100m, (_anna, 50m), (_mario, 50m)), await MovimentoAsync(_quotaTroppoAlta));
        Assert.Equal(Testo(20m, (_anna, 20m)), await MovimentoAsync(_creditoConQuota));
        Assert.Equal(Testo(300m, (_anna, 200m), (_mario, 100m)), await MovimentoAsync(_nonDiBolletta));
        // La bolletta non pagata resta senza movimento: nessun movimento creato o tolto.
        await using var db2 = NuovoContext();
        var righe = await db2.Database.SqlQuery<int>($"""
            SELECT (SELECT count(*) FROM "Movimento")::int AS "Value"
            UNION ALL
            SELECT count(*)::int FROM "Bolletta" WHERE "Id" = {_nonPagata} AND "MovimentoId" IS NULL AND "DataPagamento" IS NULL
            """).ToListAsync();
        Assert.Equal([6, 1], righe);
    }

    [Fact]
    public async Task Migrazione_non_tocca_le_bollette()
    {
        await using var db = NuovoContext();
        await db.Database.MigrateAsync();

        var importi = await db.Database.SqlQuery<decimal>($"""
            SELECT "Importo" AS "Value" FROM "Bolletta" ORDER BY "Id"
            """).ToListAsync();
        Assert.Equal([300m, 100m, 100m, 300m, -20m, 200m], importi);
    }

    [Fact]
    public async Task Ritorno_alla_migrazione_precedente_riporta_i_movimenti_all_importo_della_bolletta()
    {
        await using var db = NuovoContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync();

        await migrator.MigrateAsync(Precedente);

        Assert.Equal(Testo(300m, (_anna, 200m), (_mario, 100m)), await MovimentoAsync(_conQuota));
        Assert.Equal(Testo(200m, (_anna, 120m), (_mario, 80m)), await MovimentoAsync(_mare));
        var centesimi = (await MovimentoAsync(_centesimi)).Split(" | ");
        Assert.Equal("100.00", centesimi[0]);
        Assert.Equal(100m, centesimi[1].Split(", ").Sum(q => decimal.Parse(q.Split(':')[1], System.Globalization.CultureInfo.InvariantCulture)));
    }
}
