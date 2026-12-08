using Casa.Infrastructure;
using Casa.Infrastructure.Contesto;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Casa.Tests.Migrazioni;

// categorie — Importo nascosto nell'elenco, scenario "Categorie esistenti": dopo la migrazione
// AddImportoNascostoCategoria tutte le categorie, anche di sistema, hanno ImportoNascosto falso.
[Collection(DatabaseCollection.Nome)]
public sealed class MigrazioneImportoNascostoTests(DatabaseFixture database) : IAsyncLifetime
{
    private const string Precedente = "20261208161015_AddFornitori";
    private const string AddImportoNascosto = "20261208205752_AddImportoNascostoCategoria";

    private readonly string _connectionString = database.ConnectionStringPer("migrazione_importo_nascosto");

    private CasaDbContext NuovoContext() =>
        new(new DbContextOptionsBuilder<CasaDbContext>().UseNpgsql(_connectionString).Options,
            new AbitazioneCorrente(), TimeProvider.System);

    /// <summary>Database alla migrazione precedente, con categorie di entrata, di uscita e di sistema.</summary>
    public async Task InitializeAsync()
    {
        await using var db = NuovoContext();
        await db.Database.EnsureDeletedAsync();
        await db.GetService<IMigrator>().MigrateAsync(Precedente);

        var abitazioneId = (await db.Database.SqlQuery<int>($"""
            INSERT INTO "Abitazione" ("Nome", "CreatoIl", "ModificatoIl") VALUES ('Casa Milano', now(), now()) RETURNING "Id" AS "Value"
            """).ToListAsync()).Single();
        await CategoriaAsync(db, abitazioneId, "Stipendio", 1, diSistema: false);
        await CategoriaAsync(db, abitazioneId, "Spesa alimentare", 2, diSistema: false);
        await CategoriaAsync(db, abitazioneId, "Utenze", 2, diSistema: true);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static Task CategoriaAsync(CasaDbContext db, int abitazioneId, string nome, short tipo, bool diSistema) =>
        db.Database.ExecuteSqlAsync($"""
            INSERT INTO "Categoria" ("AbitazioneId", "Nome", "Tipo", "DiSistema", "CreatoIl", "ModificatoIl")
            VALUES ({abitazioneId}, {nome}, {tipo}, {diSistema}, now(), now())
            """);

    private static Task<List<bool>> ImportiNascostiAsync(CasaDbContext db) =>
        db.Database.SqlQuery<bool>($"""
            SELECT "ImportoNascosto" AS "Value" FROM "Categoria" ORDER BY "Id"
            """).ToListAsync();

    private static async Task<bool> ColonnaEsisteAsync(CasaDbContext db) =>
        (await db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM information_schema.columns
            WHERE table_name = 'Categoria' AND column_name = 'ImportoNascosto'
            """).ToListAsync()).Single() == 1;

    [Fact]
    public async Task Migrazione_porta_tutte_le_categorie_esistenti_a_importo_non_nascosto()
    {
        await using var db = NuovoContext();

        await db.GetService<IMigrator>().MigrateAsync(AddImportoNascosto);

        Assert.Equal([false, false, false], await ImportiNascostiAsync(db));
    }

    [Fact]
    public async Task Ritorno_alla_migrazione_precedente_elimina_la_colonna()
    {
        await using var db = NuovoContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(AddImportoNascosto);
        Assert.True(await ColonnaEsisteAsync(db));

        await migrator.MigrateAsync(Precedente);

        Assert.False(await ColonnaEsisteAsync(db));
    }
}
