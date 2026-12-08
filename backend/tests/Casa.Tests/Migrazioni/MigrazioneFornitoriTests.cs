using Casa.Infrastructure;
using Casa.Infrastructure.Contesto;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Casa.Tests.Migrazioni;

// utenze — Fornitori esistenti nell'anagrafica: la migrazione AddFornitori ricava i fornitori dai testi delle utenze.
[Collection(DatabaseCollection.Nome)]
public sealed class MigrazioneFornitoriTests(DatabaseFixture database) : IAsyncLifetime
{
    private const string Precedente = "20261208145155_AddChiaveClientMovimento";
    private const string AddFornitori = "20261208161015_AddFornitori";

    private readonly string _connectionString = database.ConnectionStringPer("migrazione_fornitori");
    private int _milano;
    private int _mare;

    private CasaDbContext NuovoContext() =>
        new(new DbContextOptionsBuilder<CasaDbContext>().UseNpgsql(_connectionString).Options,
            new AbitazioneCorrente(), TimeProvider.System);

    /// <summary>Database alla migrazione precedente, con le utenze dello scenario (fornitore ancora testo).</summary>
    public async Task InitializeAsync()
    {
        await using var db = NuovoContext();
        await db.Database.EnsureDeletedAsync();
        await db.GetService<IMigrator>().MigrateAsync(Precedente);

        _milano = await AbitazioneAsync(db, "Casa Milano");
        _mare = await AbitazioneAsync(db, "Casa al mare");
        await UtenzaAsync(db, _milano, "Luce casa", 1, "EnergiaX");
        await UtenzaAsync(db, _milano, "Gas casa", 2, "energiax ");
        await UtenzaAsync(db, _milano, "Fibra casa", 4, null);
        await UtenzaAsync(db, _milano, "Acqua casa", 3, "   ");
        await UtenzaAsync(db, _mare, "Luce mare", 1, " EnergiaX");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static async Task<int> AbitazioneAsync(CasaDbContext db, string nome) =>
        (await db.Database.SqlQuery<int>($"""
            INSERT INTO "Abitazione" ("Nome", "CreatoIl", "ModificatoIl") VALUES ({nome}, now(), now()) RETURNING "Id" AS "Value"
            """).ToListAsync()).Single();

    private static Task UtenzaAsync(CasaDbContext db, int abitazioneId, string nome, short tipo, string? fornitore) =>
        db.Database.ExecuteSqlAsync($"""
            INSERT INTO "Utenza" ("AbitazioneId", "Nome", "Tipo", "Fornitore", "CreatoIl", "ModificatoIl")
            VALUES ({abitazioneId}, {nome}, {tipo}, {fornitore}, now(), now())
            """);

    private sealed record UtenzaMigrata(int AbitazioneId, string Nome, string? Fornitore);

    /// <summary>Utenze con il nome del fornitore collegato, dopo la migrazione.</summary>
    private static Task<List<UtenzaMigrata>> UtenzeAsync(CasaDbContext db) =>
        db.Database.SqlQuery<UtenzaMigrata>($"""
            SELECT u."AbitazioneId", u."Nome", f."Nome" AS "Fornitore"
            FROM "Utenza" u LEFT JOIN "Fornitore" f ON f."Id" = u."FornitoreId"
            ORDER BY u."Id"
            """).ToListAsync();

    private sealed record FornitoreMigrato(int Id, int AbitazioneId, string Nome, bool Attiva);

    private static Task<List<FornitoreMigrato>> FornitoriAsync(CasaDbContext db) =>
        db.Database.SqlQuery<FornitoreMigrato>($"""
            SELECT "Id", "AbitazioneId", "Nome", "Attiva" FROM "Fornitore" ORDER BY "AbitazioneId", "Id"
            """).ToListAsync();

    [Fact]
    public async Task Migrazione_crea_un_fornitore_per_testo_e_collega_le_utenze()
    {
        await using var db = NuovoContext();

        await db.GetService<IMigrator>().MigrateAsync(AddFornitori);

        var milano = (await FornitoriAsync(db)).Where(f => f.AbitazioneId == _milano).ToList();
        var energiaX = Assert.Single(milano);
        Assert.Equal(("EnergiaX", true), (energiaX.Nome, energiaX.Attiva));
        Assert.Equal(
            [
                new UtenzaMigrata(_milano, "Luce casa", "EnergiaX"),
                new UtenzaMigrata(_milano, "Gas casa", "EnergiaX"),
                new UtenzaMigrata(_milano, "Fibra casa", null),
                new UtenzaMigrata(_milano, "Acqua casa", null),
            ],
            (await UtenzeAsync(db)).Where(u => u.AbitazioneId == _milano));
    }

    [Fact]
    public async Task Stesso_fornitore_in_due_abitazioni_diventa_un_fornitore_per_abitazione()
    {
        await using var db = NuovoContext();

        await db.GetService<IMigrator>().MigrateAsync(AddFornitori);

        var fornitori = await FornitoriAsync(db);
        Assert.Equal(2, fornitori.Count);
        Assert.Equal([_milano, _mare], fornitori.Select(f => f.AbitazioneId));
        Assert.All(fornitori, f => Assert.Equal("EnergiaX", f.Nome));
        Assert.Contains(new UtenzaMigrata(_mare, "Luce mare", "EnergiaX"), await UtenzeAsync(db));
    }

    [Fact]
    public async Task Ritorno_alla_migrazione_precedente_ripristina_il_testo_del_fornitore()
    {
        await using var db = NuovoContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(AddFornitori);

        await migrator.MigrateAsync(Precedente);

        var testi = await db.Database.SqlQuery<string?>($"""
            SELECT "Fornitore" AS "Value" FROM "Utenza" WHERE "AbitazioneId" = {_milano} ORDER BY "Id"
            """).ToListAsync();
        Assert.Equal(["EnergiaX", "EnergiaX", null, null], testi);
    }
}
