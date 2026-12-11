using Casa.Infrastructure;
using Casa.Infrastructure.Contesto;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Casa.Tests.Migrazioni;

// dare-avere: la migrazione AddDareAvere crea la tabella con i vincoli e le due impostazioni,
// senza toccare la generazione degli Id delle abitazioni.
[Collection(DatabaseCollection.Nome)]
public sealed class MigrazioneDareAvereTests(DatabaseFixture database) : IAsyncLifetime
{
    private const string Precedente = "20261210123551_AddConti";
    private const string AddDareAvere = "20261211113627_AddDareAvere";

    private readonly string _connectionString = database.ConnectionStringPer("migrazione_dare_avere");

    private CasaDbContext NuovoContext() =>
        new(new DbContextOptionsBuilder<CasaDbContext>().UseNpgsql(_connectionString).Options,
            new AbitazioneCorrente(), TimeProvider.System);

    /// <summary>Database alla migrazione precedente, con un'abitazione.</summary>
    public async Task InitializeAsync()
    {
        await using var db = NuovoContext();
        await db.Database.EnsureDeletedAsync();
        await db.GetService<IMigrator>().MigrateAsync(Precedente);
        await NuovaAbitazioneAsync(db);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static async Task<int> NuovaAbitazioneAsync(CasaDbContext db) =>
        (await db.Database.SqlQuery<int>($"""
            INSERT INTO "Abitazione" ("Nome", "CreatoIl", "ModificatoIl") VALUES ('Casa Milano', now(), now()) RETURNING "Id" AS "Value"
            """).ToListAsync()).Single();

    private static async Task<List<string>> ColonneAsync(CasaDbContext db, string tabella) =>
        await db.Database.SqlQuery<string>($"""
            SELECT column_name::text AS "Value" FROM information_schema.columns WHERE table_name = {tabella}
            """).ToListAsync();

    private static async Task<List<string>> VincoliAsync(CasaDbContext db) =>
        await db.Database.SqlQuery<string>($"""
            SELECT conname::text AS "Value" FROM pg_constraint
            UNION ALL SELECT indexname::text FROM pg_indexes
            """).ToListAsync();

    [Fact]
    public async Task Crea_tabella_colonne_e_vincoli()
    {
        await using var db = NuovoContext();

        await db.GetService<IMigrator>().MigrateAsync(AddDareAvere);

        Assert.Equal(
            new[]
            {
                "AbitazioneId", "Controparte", "CreatoDaUtenteId", "CreatoIl", "Data", "Descrizione", "Id",
                "Importo", "ModificatoIl", "MovimentoId", "Tipo",
            },
            (await ColonneAsync(db, "VoceDareAvere")).Order(StringComparer.Ordinal));
        var abitazione = await ColonneAsync(db, "Abitazione");
        Assert.Contains("CategoriaDebitiId", abitazione);
        Assert.Contains("CategoriaCreditiId", abitazione);
        var vincoli = await VincoliAsync(db);
        string[] attesi =
        [
            "CK_VoceDareAvere_Tipo",
            "CK_VoceDareAvere_Controparte",
            "CK_VoceDareAvere_Importo",
            "FK_VoceDareAvere_Movimento_AbitazioneId_MovimentoId",
            "FK_Abitazione_Categoria_Id_CategoriaDebitiId",
            "FK_Abitazione_Categoria_Id_CategoriaCreditiId",
            "IX_VoceDareAvere_MovimentoId",
            "IX_VoceDareAvere_AbitazioneId_CreatoDaUtenteId_Data",
        ];
        Assert.All(attesi, nome => Assert.Contains(nome, vincoli));

        // L'Id delle abitazioni resta generato dal database.
        Assert.True(await NuovaAbitazioneAsync(db) > 1);
    }

    [Fact]
    public async Task Ritorno_alla_migrazione_precedente_elimina_tabella_e_colonne()
    {
        await using var db = NuovoContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(AddDareAvere);

        await migrator.MigrateAsync(Precedente);

        Assert.Empty(await ColonneAsync(db, "VoceDareAvere"));
        Assert.DoesNotContain("CategoriaDebitiId", await ColonneAsync(db, "Abitazione"));
        Assert.True(await NuovaAbitazioneAsync(db) > 1);
    }
}
