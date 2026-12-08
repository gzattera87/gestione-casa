using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Casa.Tests.Ripartizione;

/// <summary>Vincoli delle tabelle della ripartizione, verificati con SQL diretto.</summary>
public sealed class RipartizioneDbTests(DatabaseFixture database) : ApiTestBase(database)
{
    private async Task<(ClientAnagrafiche Client, int MovimentoId)> UscitaAsync()
    {
        var client = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));
        var spesa = (await client.CategorieAsync()).Single(c => c.Nome == "Spesa alimentare");
        var conto = (await client.ModalitaAsync()).Single(m => m.Nome == "Conto corrente");
        var id = await ConDbAsync(db => db.Database.SqlQuery<int>($"""
            INSERT INTO "Movimento" ("AbitazioneId", "Tipo", "Data", "Importo", "CategoriaId", "ModalitaPagamentoId",
                "CreatoDaUtenteId", "PagatoDaUtenteId", "Divisione", "CreatoIl", "ModificatoIl")
            VALUES ({client.AbitazioneId}, 2, {new DateOnly(2027, 1, 10)}, 100, {spesa.Id}, {conto.Id},
                {client.UtenteId}, {client.UtenteId}, 2, now(), now())
            RETURNING "Id" AS "Value"
            """).ToListAsync());
        return (client, id.Single());
    }

    private Task<int> InserisciQuotaAsync(int abitazioneId, int movimentoId, int utenteId, decimal importo) =>
        ConDbAsync(db => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "QuotaMovimento" ("AbitazioneId", "MovimentoId", "UtenteId", "Importo", "CreatoIl", "ModificatoIl")
            VALUES ({abitazioneId}, {movimentoId}, {utenteId}, {importo}, now(), now())
            """));

    private Task<int> ContaQuoteAsync(int movimentoId) =>
        ConDbAsync(db => db.Database
            .SqlQuery<int>($"""SELECT count(*)::int AS "Value" FROM "QuotaMovimento" WHERE "MovimentoId" = {movimentoId}""")
            .SingleAsync());

    [Fact]
    public async Task Eliminare_un_movimento_elimina_le_sue_quote()
    {
        var (client, movimentoId) = await UscitaAsync();
        await InserisciQuotaAsync(client.AbitazioneId, movimentoId, client.UtenteId, 100m);
        Assert.Equal(1, await ContaQuoteAsync(movimentoId));

        await ConDbAsync(db => db.Database.ExecuteSqlInterpolatedAsync($"""DELETE FROM "Movimento" WHERE "Id" = {movimentoId}"""));

        Assert.Equal(0, await ContaQuoteAsync(movimentoId));
    }

    [Fact]
    public async Task Quota_con_abitazione_diversa_da_quella_del_movimento_e_rifiutata()
    {
        var (_, movimentoId) = await UscitaAsync();
        var (altra, _) = await UscitaAsync();

        var errore = await Assert.ThrowsAsync<PostgresException>(
            () => InserisciQuotaAsync(altra.AbitazioneId, movimentoId, altra.UtenteId, 100m));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, errore.SqlState);
    }

    [Fact]
    public async Task Divisione_su_un_entrata_e_rifiutata_dal_check()
    {
        var (_, movimentoId) = await UscitaAsync();

        var errore = await Assert.ThrowsAsync<PostgresException>(() => ConDbAsync(db =>
            db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Movimento" SET "Tipo" = 1 WHERE "Id" = {movimentoId}""")));

        Assert.Equal(PostgresErrorCodes.CheckViolation, errore.SqlState);
        Assert.Equal("CK_Movimento_Ripartizione", errore.ConstraintName);
    }

    [Fact]
    public async Task Ripartizione_attiva_senza_data_e_rifiutata_dal_check()
    {
        var (client, _) = await UscitaAsync();

        var errore = await Assert.ThrowsAsync<PostgresException>(() => ConDbAsync(db =>
            db.Database.ExecuteSqlInterpolatedAsync(
                $"""UPDATE "Abitazione" SET "RipartizioneAttiva" = true WHERE "Id" = {client.AbitazioneId}""")));

        Assert.Equal("CK_Abitazione_Ripartizione", errore.ConstraintName);
    }

    [Fact]
    public async Task Peso_oltre_cento_e_regolamento_verso_se_stessi_sono_rifiutati()
    {
        var (client, _) = await UscitaAsync();

        var peso = await Assert.ThrowsAsync<PostgresException>(() => ConDbAsync(db =>
            db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "QuotaMembro" ("AbitazioneId", "UtenteId", "Peso", "CreatoIl", "ModificatoIl")
                VALUES ({client.AbitazioneId}, {client.UtenteId}, 101, now(), now())
                """)));
        var regolamento = await Assert.ThrowsAsync<PostgresException>(() => ConDbAsync(db =>
            db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "Regolamento" ("AbitazioneId", "DaUtenteId", "AUtenteId", "Importo", "Data", "CreatoDaUtenteId", "CreatoIl", "ModificatoIl")
                VALUES ({client.AbitazioneId}, {client.UtenteId}, {client.UtenteId}, 10, {new DateOnly(2027, 1, 10)}, {client.UtenteId}, now(), now())
                """)));

        Assert.Equal("CK_QuotaMembro_Peso", peso.ConstraintName);
        Assert.Equal("CK_Regolamento_Persone", regolamento.ConstraintName);
    }
}
