using System.Net;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Casa.Tests.Anagrafiche;

/// <summary>Vincoli della tabella SogliaSpesa, verificati con SQL diretto (senza passare dall'API).</summary>
public sealed class SoglieSpesaDbTests(DatabaseFixture database) : ApiTestBase(database)
{
    private Task<int> InserisciSogliaAsync(int abitazioneId, int categoriaId, decimal importo, short percentuale) =>
        ConDbAsync(db => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "SogliaSpesa" ("AbitazioneId", "CategoriaId", "Periodo", "Importo", "PercentualeAvviso", "CreatoIl", "ModificatoIl")
            VALUES ({abitazioneId}, {categoriaId}, 1, {importo}, {percentuale}, now(), now())
            """));

    private Task<int> ContaSoglieAsync(int categoriaId) =>
        ConDbAsync(db => db.Database
            .SqlQuery<int>($"""SELECT count(*)::int AS "Value" FROM "SogliaSpesa" WHERE "CategoriaId" = {categoriaId}""")
            .SingleAsync());

    [Theory]
    [InlineData(0, 80, "CK_SogliaSpesa_Importo")]
    [InlineData(-5, 80, "CK_SogliaSpesa_Importo")]
    [InlineData(300, 120, "CK_SogliaSpesa_PercentualeAvviso")]
    [InlineData(300, 0, "CK_SogliaSpesa_PercentualeAvviso")]
    public async Task Soglia_con_valori_fuori_dai_vincoli_e_rifiutata_dal_database(
        decimal importo, short percentuale, string vincolo)
    {
        var client = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));
        var categoria = await client.CreaCategoriaAsync("Animali");

        var errore = await Assert.ThrowsAsync<PostgresException>(
            () => InserisciSogliaAsync(client.AbitazioneId, categoria.Id, importo, percentuale));

        Assert.Equal(PostgresErrorCodes.CheckViolation, errore.SqlState);
        Assert.Equal(vincolo, errore.ConstraintName);
    }

    [Fact]
    public async Task Soglia_su_una_categoria_di_un_altra_abitazione_e_rifiutata_dalla_FK_composita()
    {
        var milano = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));
        var mare = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));
        var categoriaMare = await mare.CreaCategoriaAsync("Animali");

        var errore = await Assert.ThrowsAsync<PostgresException>(
            () => InserisciSogliaAsync(milano.AbitazioneId, categoriaMare.Id, 100m, 80));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, errore.SqlState);
    }

    [Fact]
    public async Task Eliminare_una_categoria_mai_usata_cancella_le_sue_soglie()
    {
        var client = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));
        var categoria = await client.CreaCategoriaAsync("Animali");
        await InserisciSogliaAsync(client.AbitazioneId, categoria.Id, 300m, 80);
        await InserisciSogliaAsync(client.AbitazioneId, categoria.Id, 3000m, 90);
        Assert.Equal(2, await ContaSoglieAsync(categoria.Id));

        var risposta = await client.Http.DeleteAsync($"{client.Categorie}/{categoria.Id}");

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.Equal(0, await ContaSoglieAsync(categoria.Id));
    }
}
