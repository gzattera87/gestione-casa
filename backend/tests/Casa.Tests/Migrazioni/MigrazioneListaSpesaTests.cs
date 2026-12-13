using Casa.Infrastructure;
using Casa.Infrastructure.Contesto;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Casa.Tests.Migrazioni;

// lista-spesa: la migrazione AddListaSpesa crea le due tabelle con vincoli e indici e si annulla.
[Collection(DatabaseCollection.Nome)]
public sealed class MigrazioneListaSpesaTests(DatabaseFixture database) : IAsyncLifetime
{
    private const string Precedente = "20261211113627_AddDareAvere";
    private const string AddListaSpesa = "20261213194403_AddListaSpesa";

    private readonly string _connectionString = database.ConnectionStringPer("migrazione_lista_spesa");

    private CasaDbContext NuovoContext() =>
        new(new DbContextOptionsBuilder<CasaDbContext>().UseNpgsql(_connectionString).Options,
            new AbitazioneCorrente(), TimeProvider.System);

    public async Task InitializeAsync()
    {
        await using var db = NuovoContext();
        await db.Database.EnsureDeletedAsync();
        await db.GetService<IMigrator>().MigrateAsync(Precedente);
    }

    public Task DisposeAsync() => Task.CompletedTask;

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
    public async Task Crea_tabelle_vincoli_e_indici()
    {
        await using var db = NuovoContext();

        await db.GetService<IMigrator>().MigrateAsync(AddListaSpesa);

        Assert.Equal(
            new[] { "AbitazioneId", "CreatoDaUtenteId", "CreatoIl", "Id", "ModificatoIl", "Nome" },
            (await ColonneAsync(db, "ListaSpesa")).Order(StringComparer.Ordinal));
        Assert.Equal(
            new[]
            {
                "AbitazioneId", "AcquistatoDaUtenteId", "AcquistatoIl", "CreatoDaUtenteId", "CreatoIl", "Id",
                "ListaSpesaId", "ModificatoIl", "Nome", "Nota", "Quantita",
            },
            (await ColonneAsync(db, "ArticoloSpesa")).Order(StringComparer.Ordinal));
        var vincoli = await VincoliAsync(db);
        string[] attesi =
        [
            "CK_ListaSpesa_Nome",
            "CK_ArticoloSpesa_Nome",
            "CK_ArticoloSpesa_Acquisto",
            "AK_ListaSpesa_AbitazioneId_Id",
            "FK_ArticoloSpesa_ListaSpesa_AbitazioneId_ListaSpesaId",
            "IX_ArticoloSpesa_ListaSpesaId",
            "IX_ListaSpesa_AbitazioneId_lower_Nome",
            "IX_ArticoloSpesa_ListaSpesaId_lower_Nome_DaAcquistare",
        ];
        Assert.All(attesi, nome => Assert.Contains(nome, vincoli));
        var parziale = (await db.Database.SqlQuery<string>($"""
            SELECT indexdef AS "Value" FROM pg_indexes
            WHERE indexname = 'IX_ArticoloSpesa_ListaSpesaId_lower_Nome_DaAcquistare'
            """).ToListAsync()).Single();
        Assert.Contains("WHERE (\"AcquistatoIl\" IS NULL)", parziale);
    }

    [Fact]
    public async Task Ritorno_alla_migrazione_precedente_elimina_le_tabelle()
    {
        await using var db = NuovoContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(AddListaSpesa);

        await migrator.MigrateAsync(Precedente);

        Assert.Empty(await ColonneAsync(db, "ListaSpesa"));
        Assert.Empty(await ColonneAsync(db, "ArticoloSpesa"));
    }
}
