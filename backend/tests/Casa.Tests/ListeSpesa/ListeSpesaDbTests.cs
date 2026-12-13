using System.Net;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Casa.Tests.ListeSpesa;

// lista-spesa — Vincoli del database: cascate e indice sui duplicati da acquistare.
public sealed class ListeSpesaDbTests(DatabaseFixture database) : ListeSpesaTestBase(database)
{
    private Task<int> ContaArticoliAsync(int abitazioneId) =>
        ConDbAsync(db => db.ArticoliSpesa.IgnoreQueryFilters().CountAsync(a => a.AbitazioneId == abitazioneId));

    [Fact]
    public async Task Eliminare_una_lista_elimina_i_suoi_articoli()
    {
        var (mario, _) = await NuovaCoppiaAsync();
        var lista = await CreaListaAsync(mario);
        await CreaArticoloAsync(mario, lista.Id, "Latte");

        await ConDbAsync(db => db.ListeSpesa.IgnoreQueryFilters().Where(l => l.Id == lista.Id).ExecuteDeleteAsync());

        Assert.Equal(0, await ContaArticoliAsync(mario.Client.AbitazioneId));
    }

    [Fact]
    public async Task Eliminare_l_abitazione_con_liste_e_articoli_acquistati_riesce()
    {
        var (mario, anna) = await NuovaCoppiaAsync();
        var lista = await CreaListaAsync(mario);
        var latte = await CreaArticoloAsync(mario, lista.Id, "Latte");
        (await SpuntaAsync(anna, lista.Id, latte.Id)).EnsureSuccessStatusCode();
        var id = mario.Client.AbitazioneId;

        var risposta = await mario.Client.Http.DeleteAsync($"/api/v1/abitazioni/{id}");

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.Equal(0, await ContaArticoliAsync(id));
        Assert.False(await ConDbAsync(db => db.ListeSpesa.IgnoreQueryFilters().AnyAsync(l => l.AbitazioneId == id)));
    }

    [Fact]
    public async Task L_indice_rifiuta_due_omonimi_da_acquistare_nella_stessa_lista()
    {
        var (mario, _) = await NuovaCoppiaAsync();
        var lista = await CreaListaAsync(mario);
        var latte = await CreaArticoloAsync(mario, lista.Id, "Latte");

        var errore = await Assert.ThrowsAsync<PostgresException>(() => ConDbAsync(db => db.Database.ExecuteSqlAsync($"""
            INSERT INTO "ArticoloSpesa" ("AbitazioneId", "ListaSpesaId", "Nome", "CreatoDaUtenteId", "CreatoIl", "ModificatoIl")
            SELECT "AbitazioneId", "ListaSpesaId", 'LATTE', "CreatoDaUtenteId", now(), now()
            FROM "ArticoloSpesa" WHERE "Id" = {latte.Id}
            """)));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, errore.SqlState);
        Assert.Equal("IX_ArticoloSpesa_ListaSpesaId_lower_Nome_DaAcquistare", errore.ConstraintName);
    }
}
