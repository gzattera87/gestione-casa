using Casa.Infrastructure;
using Casa.Infrastructure.Contesto;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Casa.Tests.Migrazioni;

// conti — Conversione delle modalità di tipo Conto esistenti: dopo la migrazione AddConti ogni modalità
// di tipo Conto ha generato un conto (stesso nome, saldo iniziale, data, titolare come intestatario) a cui
// sono collegate la modalità e le carte addebitate; le altre modalità restano senza conto e il saldo non cambia.
[Collection(DatabaseCollection.Nome)]
public sealed class MigrazioneContiTests(DatabaseFixture database) : IAsyncLifetime
{
    private const string Precedente = "20261209110018_AddPromemoriaScadenze";
    private const string AddConti = "20261210123551_AddConti";

    private readonly string _connectionString = database.ConnectionStringPer("migrazione_conti");

    private int _mario;
    private int _contoBancaX;
    private int _carta;
    private int _contoDeposito;
    private int _satispay;
    private decimal _saldoDepositoPrima;

    private CasaDbContext NuovoContext() =>
        new(new DbContextOptionsBuilder<CasaDbContext>().UseNpgsql(_connectionString).Options,
            new AbitazioneCorrente(), TimeProvider.System);

    /// <summary>
    /// Database alla migrazione precedente: "Conto BancaX" (Conto, titolare Mario, 1.000 € al 01/01/2027)
    /// con "Carta di credito" addebitata, "Conto deposito" (Conto, senza titolare, nessuna carta) con
    /// movimenti, e "Satispay" (PortafoglioDigitale) con saldo iniziale.
    /// </summary>
    public async Task InitializeAsync()
    {
        await using var db = NuovoContext();
        await db.Database.EnsureDeletedAsync();
        await db.GetService<IMigrator>().MigrateAsync(Precedente);

        _mario = await IdAsync(db, $"""
            INSERT INTO "Utente" ("FirebaseUid", "Email", "NomeVisualizzato", "CreatoIl", "ModificatoIl")
            VALUES ('uid-mario', 'mario@example.com', 'Mario', now(), now()) RETURNING "Id" AS "Value"
            """);
        var casa = await IdAsync(db, $"""
            INSERT INTO "Abitazione" ("Nome", "CreatoIl", "ModificatoIl") VALUES ('Casa Milano', now(), now()) RETURNING "Id" AS "Value"
            """);
        var stipendio = await IdAsync(db, $"""
            INSERT INTO "Categoria" ("AbitazioneId", "Nome", "Tipo", "CreatoIl", "ModificatoIl")
            VALUES ({casa}, 'Stipendio', 1, now(), now()) RETURNING "Id" AS "Value"
            """);
        var spesa = await IdAsync(db, $"""
            INSERT INTO "Categoria" ("AbitazioneId", "Nome", "Tipo", "CreatoIl", "ModificatoIl")
            VALUES ({casa}, 'Spesa', 2, now(), now()) RETURNING "Id" AS "Value"
            """);

        var dataSaldo = new DateOnly(2027, 1, 1);
        _contoBancaX = await IdAsync(db, $"""
            INSERT INTO "ModalitaPagamento" ("AbitazioneId", "Nome", "Tipo", "TitolareUtenteId", "SaldoIniziale",
                                             "DataSaldoIniziale", "Icona", "Ordine", "CreatoIl", "ModificatoIl")
            VALUES ({casa}, 'Conto BancaX', 1, {_mario}, 1000.00, {dataSaldo}, 'business', 0, now(), now())
            RETURNING "Id" AS "Value"
            """);
        _carta = await IdAsync(db, $"""
            INSERT INTO "ModalitaPagamento" ("AbitazioneId", "Nome", "Tipo", "ContoAddebitoId", "Ordine", "CreatoIl", "ModificatoIl")
            VALUES ({casa}, 'Carta di credito', 2, {_contoBancaX}, 1, now(), now()) RETURNING "Id" AS "Value"
            """);
        _contoDeposito = await IdAsync(db, $"""
            INSERT INTO "ModalitaPagamento" ("AbitazioneId", "Nome", "Tipo", "SaldoIniziale", "DataSaldoIniziale",
                                             "Ordine", "Attiva", "CreatoIl", "ModificatoIl")
            VALUES ({casa}, 'Conto deposito', 1, 2000.00, {dataSaldo}, 2, false, now(), now()) RETURNING "Id" AS "Value"
            """);
        _satispay = await IdAsync(db, $"""
            INSERT INTO "ModalitaPagamento" ("AbitazioneId", "Nome", "Tipo", "SaldoIniziale", "Ordine", "CreatoIl", "ModificatoIl")
            VALUES ({casa}, 'Satispay', 4, 50.00, 3, now(), now()) RETURNING "Id" AS "Value"
            """);

        await MovimentoAsync(db, casa, _mario, 1, new DateOnly(2027, 2, 1), 1000m, _contoDeposito, stipendio, null);
        await MovimentoAsync(db, casa, _mario, 2, new DateOnly(2027, 2, 2), 400m, _contoDeposito, spesa, null);
        await MovimentoAsync(db, casa, _mario, 2, new DateOnly(2026, 12, 1), 99m, _contoDeposito, spesa, null);
        await MovimentoAsync(db, casa, _mario, 3, new DateOnly(2027, 2, 3), 100m, _contoDeposito, null, _satispay);
        await MovimentoAsync(db, casa, _mario, 3, new DateOnly(2027, 2, 4), 100m, _satispay, null, _contoDeposito);

        _saldoDepositoPrima = await SaldoModalitaPrimaAsync(db, _contoDeposito);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static async Task<int> IdAsync(CasaDbContext db, FormattableString sql) =>
        (await db.Database.SqlQuery<int>(sql).ToListAsync()).Single();

    private static Task MovimentoAsync(
        CasaDbContext db, int abitazioneId, int utenteId, short tipo, DateOnly data, decimal importo,
        int modalitaId, int? categoriaId, int? destinazioneId) =>
        db.Database.ExecuteSqlAsync($"""
            INSERT INTO "Movimento" ("AbitazioneId", "Tipo", "Data", "Importo", "CategoriaId", "ModalitaPagamentoId",
                                     "ModalitaDestinazioneId", "CreatoDaUtenteId", "CreatoIl", "ModificatoIl")
            VALUES ({abitazioneId}, {tipo}, {data}, {importo}, {categoriaId}, {modalitaId}, {destinazioneId}, {utenteId}, now(), now())
            """);

    /// <summary>Saldo della modalità con la formula precedente alla migrazione (saldo per modalità).</summary>
    private static async Task<decimal> SaldoModalitaPrimaAsync(CasaDbContext db, int modalitaId) =>
        (await db.Database.SqlQuery<decimal>($"""
            SELECT m."SaldoIniziale" + COALESCE((
                SELECT sum(CASE WHEN mv."Tipo" = 1 THEN mv."Importo"
                                WHEN mv."Tipo" = 2 THEN -mv."Importo"
                                WHEN mv."ModalitaDestinazioneId" = m."Id" THEN mv."Importo"
                                ELSE -mv."Importo" END)
                FROM "Movimento" mv
                WHERE (mv."ModalitaPagamentoId" = m."Id" OR mv."ModalitaDestinazioneId" = m."Id")
                  AND (m."DataSaldoIniziale" IS NULL OR mv."Data" >= m."DataSaldoIniziale")), 0) AS "Value"
            FROM "ModalitaPagamento" m WHERE m."Id" = {modalitaId}
            """).ToListAsync()).Single();

    /// <summary>Saldo del conto con la formula dei conti (design D2).</summary>
    private static async Task<decimal> SaldoContoDopoAsync(CasaDbContext db, int contoId) =>
        (await db.Database.SqlQuery<decimal>($"""
            SELECT c."SaldoIniziale"
                + COALESCE((SELECT sum(CASE WHEN mv."Tipo" = 1 THEN mv."Importo" ELSE -mv."Importo" END)
                            FROM "Movimento" mv JOIN "ModalitaPagamento" o ON o."Id" = mv."ModalitaPagamentoId"
                            WHERE o."ContoId" = c."Id"
                              AND (c."DataSaldoIniziale" IS NULL OR mv."Data" >= c."DataSaldoIniziale")), 0)
                + COALESCE((SELECT sum(mv."Importo")
                            FROM "Movimento" mv JOIN "ModalitaPagamento" d ON d."Id" = mv."ModalitaDestinazioneId"
                            WHERE mv."Tipo" = 3 AND d."ContoId" = c."Id"
                              AND (c."DataSaldoIniziale" IS NULL OR mv."Data" >= c."DataSaldoIniziale")), 0) AS "Value"
            FROM "Conto" c WHERE c."Id" = {contoId}
            """).ToListAsync()).Single();

    private sealed record ContoMigrato(int Id, string Nome, decimal SaldoIniziale, DateOnly? DataSaldoIniziale, bool Attivo);

    private static async Task<ContoMigrato> ContoAsync(CasaDbContext db, string nome) =>
        (await db.Database.SqlQuery<ContoMigrato>($"""
            SELECT "Id", "Nome", "SaldoIniziale", "DataSaldoIniziale", "Attivo" FROM "Conto" WHERE "Nome" = {nome}
            """).ToListAsync()).Single();

    private static async Task<int?> ContoDellaModalitaAsync(CasaDbContext db, int modalitaId) =>
        (await db.Database.SqlQuery<int?>($"""
            SELECT "ContoId" AS "Value" FROM "ModalitaPagamento" WHERE "Id" = {modalitaId}
            """).ToListAsync()).Single();

    private static Task<List<int>> IntestatariAsync(CasaDbContext db, int contoId) =>
        db.Database.SqlQuery<int>($"""
            SELECT "UtenteId" AS "Value" FROM "IntestatarioConto" WHERE "ContoId" = {contoId} ORDER BY "UtenteId"
            """).ToListAsync();

    [Fact]
    public async Task Conto_con_carta_collegata_diventa_conto_intestato_con_modalita_e_carta()
    {
        await using var db = NuovoContext();

        await db.GetService<IMigrator>().MigrateAsync(AddConti);

        var conto = await ContoAsync(db, "Conto BancaX");
        Assert.Equal(1000.00m, conto.SaldoIniziale);
        Assert.Equal(new DateOnly(2027, 1, 1), conto.DataSaldoIniziale);
        Assert.True(conto.Attivo);
        Assert.Equal([_mario], await IntestatariAsync(db, conto.Id));
        Assert.Equal(conto.Id, await ContoDellaModalitaAsync(db, _contoBancaX));
        Assert.Equal(conto.Id, await ContoDellaModalitaAsync(db, _carta));
    }

    [Fact]
    public async Task Conto_senza_titolare_ne_carte_mantiene_saldo_e_stato()
    {
        await using var db = NuovoContext();

        await db.GetService<IMigrator>().MigrateAsync(AddConti);

        var conto = await ContoAsync(db, "Conto deposito");
        Assert.False(conto.Attivo);
        Assert.Empty(await IntestatariAsync(db, conto.Id));
        Assert.Equal(conto.Id, await ContoDellaModalitaAsync(db, _contoDeposito));
        Assert.Equal(2600.00m, _saldoDepositoPrima);
        Assert.Equal(_saldoDepositoPrima, await SaldoContoDopoAsync(db, conto.Id));
    }

    [Fact]
    public async Task Altre_modalita_restano_senza_conto()
    {
        await using var db = NuovoContext();

        await db.GetService<IMigrator>().MigrateAsync(AddConti);

        Assert.Null(await ContoDellaModalitaAsync(db, _satispay));
        Assert.Equal(2, (await db.Database.SqlQuery<int>($"""SELECT count(*)::int AS "Value" FROM "Conto" """).ToListAsync()).Single());
    }

    [Fact]
    public async Task Ritorno_alla_migrazione_precedente_ripristina_saldo_e_conto_di_addebito()
    {
        await using var db = NuovoContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(AddConti);

        await migrator.MigrateAsync(Precedente);

        Assert.Equal(_saldoDepositoPrima, await SaldoModalitaPrimaAsync(db, _contoDeposito));
        var addebito = (await db.Database.SqlQuery<int?>($"""
            SELECT "ContoAddebitoId" AS "Value" FROM "ModalitaPagamento" WHERE "Id" = {_carta}
            """).ToListAsync()).Single();
        Assert.Equal(_contoBancaX, addebito);
    }
}
