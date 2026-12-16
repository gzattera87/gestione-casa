using Casa.Domain;
using Casa.Infrastructure;
using Casa.Infrastructure.Contesto;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Casa.Tests.Migrazioni;

// categorie-utenza, bollette — Abitazioni e bollette esistenti: la migrazione AddCategorieUtenza
// crea "Spesa energetica", la assegna a Luce e Gas e segna i conguagli a credito.
[Collection(DatabaseCollection.Nome)]
public sealed class MigrazioneCategorieUtenzaTests(DatabaseFixture database) : IAsyncLifetime
{
    private const string Precedente = "20261216065303_AddSaldoRaggruppato";

    private readonly string _connectionString = database.ConnectionStringPer("migrazione_categorie_utenza");
    private int _milano;
    private int _mare;

    private CasaDbContext NuovoContext() =>
        new(new DbContextOptionsBuilder<CasaDbContext>().UseNpgsql(_connectionString).Options,
            new AbitazioneCorrente(), TimeProvider.System);

    /// <summary>Database alla migrazione precedente, con utenze e bollette in due abitazioni.</summary>
    public async Task InitializeAsync()
    {
        await using var db = NuovoContext();
        await db.Database.EnsureDeletedAsync();
        await db.GetService<IMigrator>().MigrateAsync(Precedente);

        var utente = new Utente { FirebaseUid = "uid-migrazione", Email = "anna@example.com" };
        db.Utenti.Add(utente);
        await db.SaveChangesAsync();

        _milano = await AbitazioneAsync(db, "Casa Milano");
        _mare = await AbitazioneAsync(db, "Casa al mare");
        var luce = await UtenzaAsync(db, _milano, "Luce casa", 1);
        await UtenzaAsync(db, _milano, "Gas", 2);
        await UtenzaAsync(db, _milano, "Fibra", 4);
        var mare = await UtenzaAsync(db, _mare, "Luce mare", 1);
        await BollettaAsync(db, _milano, luce, utente.Id, 100m);
        await BollettaAsync(db, _milano, luce, utente.Id, -20m);
        await BollettaAsync(db, _mare, mare, utente.Id, -5m);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static async Task<int> AbitazioneAsync(CasaDbContext db, string nome) =>
        (await db.Database.SqlQuery<int>($"""
            INSERT INTO "Abitazione" ("Nome", "CreatoIl", "ModificatoIl") VALUES ({nome}, now(), now()) RETURNING "Id" AS "Value"
            """).ToListAsync()).Single();

    private static async Task<int> UtenzaAsync(CasaDbContext db, int abitazioneId, string nome, short tipo) =>
        (await db.Database.SqlQuery<int>($"""
            INSERT INTO "Utenza" ("AbitazioneId", "Nome", "Tipo", "CreatoIl", "ModificatoIl")
            VALUES ({abitazioneId}, {nome}, {tipo}, now(), now()) RETURNING "Id" AS "Value"
            """).ToListAsync()).Single();

    private static Task BollettaAsync(CasaDbContext db, int abitazioneId, int utenzaId, int utenteId, decimal importo) =>
        db.Database.ExecuteSqlAsync($"""
            INSERT INTO "Bolletta" ("AbitazioneId", "UtenzaId", "PeriodoDal", "PeriodoAl", "Importo", "DataScadenza",
                "CreatoDaUtenteId", "CreatoIl", "ModificatoIl")
            VALUES ({abitazioneId}, {utenzaId}, DATE '2026-11-01', DATE '2026-11-30', {importo}, DATE '2026-12-31',
                {utenteId}, now(), now())
            """);

    private sealed record CategoriaMigrata(int AbitazioneId, string Nome, bool Attiva);

    private sealed record UtenzaMigrata(int AbitazioneId, string Nome, string? Categoria, int? CategoriaAbitazioneId);

    private sealed record BollettaMigrata(decimal Importo, bool Conguaglio, decimal? QuotaConguaglio);

    [Fact]
    public async Task Migrazione_crea_spesa_energetica_e_la_assegna_a_luce_e_gas()
    {
        await using var db = NuovoContext();

        await db.Database.MigrateAsync();

        var categorie = await db.Database.SqlQuery<CategoriaMigrata>($"""
            SELECT "AbitazioneId", "Nome", "Attiva" FROM "CategoriaUtenza" ORDER BY "AbitazioneId"
            """).ToListAsync();
        Assert.Equal(
            [new CategoriaMigrata(_milano, "Spesa energetica", true), new CategoriaMigrata(_mare, "Spesa energetica", true)],
            categorie);
        var utenze = await db.Database.SqlQuery<UtenzaMigrata>($"""
            SELECT u."AbitazioneId", u."Nome", c."Nome" AS "Categoria", c."AbitazioneId" AS "CategoriaAbitazioneId"
            FROM "Utenza" u LEFT JOIN "CategoriaUtenza" c ON c."Id" = u."CategoriaUtenzaId"
            ORDER BY u."Id"
            """).ToListAsync();
        Assert.Equal(
            [
                new UtenzaMigrata(_milano, "Luce casa", "Spesa energetica", _milano),
                new UtenzaMigrata(_milano, "Gas", "Spesa energetica", _milano),
                new UtenzaMigrata(_milano, "Fibra", null, null),
                new UtenzaMigrata(_mare, "Luce mare", "Spesa energetica", _mare),
            ],
            utenze);
    }

    [Fact]
    public async Task Migrazione_segna_come_conguaglio_solo_le_bollette_negative()
    {
        await using var db = NuovoContext();

        await db.Database.MigrateAsync();

        var bollette = await db.Database.SqlQuery<BollettaMigrata>($"""
            SELECT "Importo", "Conguaglio", "QuotaConguaglio" FROM "Bolletta" ORDER BY "Id"
            """).ToListAsync();
        Assert.Equal(
            [new BollettaMigrata(100m, false, null), new BollettaMigrata(-20m, true, null), new BollettaMigrata(-5m, true, null)],
            bollette);
    }

    [Fact]
    public async Task Ritorno_alla_migrazione_precedente_rimuove_categorie_e_colonne()
    {
        await using var db = NuovoContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync();

        await migrator.MigrateAsync(Precedente);

        var rimasti = await db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM information_schema.columns
            WHERE table_name = 'CategoriaUtenza'
               OR column_name IN ('CategoriaUtenzaId', 'Conguaglio', 'QuotaConguaglio')
            """).ToListAsync();
        Assert.Equal(0, rimasti.Single());
    }
}
