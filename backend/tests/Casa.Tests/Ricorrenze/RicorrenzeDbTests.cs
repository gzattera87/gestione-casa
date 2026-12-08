using Casa.Infrastructure;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Casa.Tests.Ricorrenze;

/// <summary>Vincoli delle tabelle MovimentoRicorrente e Movimento, verificati con SQL diretto.</summary>
public sealed class RicorrenzeDbTests(DatabaseFixture database) : ApiTestBase(database)
{
    /// <summary>Inserisce una ricorrenza con SQL diretto (tipo 2 = uscita, 3 = giroconto) e ne restituisce l'Id.</summary>
    internal static async Task<int> InserisciRicorrenzaAsync(
        CasaApiFactory factory, ClientAnagrafiche client, short tipo, int? categoriaId, int modalitaId, int? destinazioneId, string nome = "Affitto")
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CasaDbContext>();
        var id = await db.Database.SqlQuery<int>($"""
            INSERT INTO "MovimentoRicorrente" ("AbitazioneId", "Nome", "Tipo", "Importo", "CategoriaId", "ModalitaPagamentoId",
                "ModalitaDestinazioneId", "Frequenza", "Intervallo", "DataInizio", "ProssimaData", "CreatoDaUtenteId", "CreatoIl", "ModificatoIl")
            VALUES ({client.AbitazioneId}, {nome}, {tipo}, 750, {categoriaId}, {modalitaId}, {destinazioneId}, 2, 1,
                {new DateOnly(2027, 1, 5)}, {new DateOnly(2027, 1, 5)}, {client.UtenteId}, now(), now())
            RETURNING "Id" AS "Value"
            """).ToListAsync();
        return id.Single();
    }

    private Task<int> InserisciMovimentoGeneratoAsync(ClientAnagrafiche client, int categoriaId, int modalitaId, int ricorrenzaId) =>
        ConDbAsync(db => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Movimento" ("AbitazioneId", "Tipo", "Data", "Importo", "CategoriaId", "ModalitaPagamentoId",
                "CreatoDaUtenteId", "MovimentoRicorrenteId", "DataOccorrenza", "CreatoIl", "ModificatoIl")
            VALUES ({client.AbitazioneId}, 2, {new DateOnly(2027, 2, 5)}, 750, {categoriaId}, {modalitaId},
                {client.UtenteId}, {ricorrenzaId}, {new DateOnly(2027, 2, 5)}, now(), now())
            """));

    [Fact]
    public async Task Due_movimenti_della_stessa_occorrenza_sono_rifiutati_dall_indice_univoco()
    {
        var client = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));
        var casa = (await client.CategorieAsync()).Single(c => c.Nome == "Casa");
        var conto = (await client.ModalitaAsync()).Single(m => m.Nome == "Conto corrente");
        var ricorrenzaId = await InserisciRicorrenzaAsync(Factory, client, 2, casa.Id, conto.Id, null);
        await InserisciMovimentoGeneratoAsync(client, casa.Id, conto.Id, ricorrenzaId);

        var errore = await Assert.ThrowsAsync<PostgresException>(
            () => InserisciMovimentoGeneratoAsync(client, casa.Id, conto.Id, ricorrenzaId));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, errore.SqlState);
        Assert.Equal("IX_Movimento_MovimentoRicorrenteId_DataOccorrenza", errore.ConstraintName);
    }

    [Fact]
    public async Task Giroconto_ricorrente_senza_destinazione_e_rifiutato_dal_check()
    {
        var client = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));
        var conto = (await client.ModalitaAsync()).Single(m => m.Nome == "Conto corrente");

        var errore = await Assert.ThrowsAsync<PostgresException>(
            () => InserisciRicorrenzaAsync(Factory, client, 3, null, conto.Id, null));

        Assert.Equal(PostgresErrorCodes.CheckViolation, errore.SqlState);
        Assert.Equal("CK_MovimentoRicorrente_Coerenza", errore.ConstraintName);
    }

    [Fact]
    public async Task Nome_duplicato_senza_distinzione_di_maiuscole_e_rifiutato()
    {
        var client = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));
        var casa = (await client.CategorieAsync()).Single(c => c.Nome == "Casa");
        var conto = (await client.ModalitaAsync()).Single(m => m.Nome == "Conto corrente");
        await InserisciRicorrenzaAsync(Factory, client, 2, casa.Id, conto.Id, null, "Affitto");

        var errore = await Assert.ThrowsAsync<PostgresException>(
            () => InserisciRicorrenzaAsync(Factory, client, 2, casa.Id, conto.Id, null, "AFFITTO"));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, errore.SqlState);
    }
}
