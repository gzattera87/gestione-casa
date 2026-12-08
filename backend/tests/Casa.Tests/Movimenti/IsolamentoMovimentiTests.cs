using System.Net;
using Casa.Api.Movimenti;
using Casa.Domain;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.Movimenti;

// 4.4 — Riferimento a modalità di altra abitazione → 400; lettura movimento di altra abitazione → 404
public sealed class IsolamentoMovimentiTests(DatabaseFixture database) : MovimentiTestBase(database)
{
    [Fact]
    public async Task Fornitore_di_un_altra_abitazione_risponde_400_e_non_salva()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        var bagni = await mare.Client.CreaFornitoreAsync("Bagni Aurora");

        var risposta = await milano.PostAsync(new MovimentoRichiesta(
            TipoMovimento.Uscita, Gennaio10, 10m, milano.Categoria("Svago"), milano.Conto, FornitoreId: bagni.Id));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        Assert.Contains("fornitoreId", await risposta.Content.ReadAsStringAsync());
        Assert.Equal(0, await ConDbAsync(db => db.Movimenti.IgnoreQueryFilters().CountAsync(m => m.AbitazioneId == milano.Client.AbitazioneId)));
    }

    [Fact]
    public async Task Filtro_con_fornitore_di_un_altra_abitazione_non_restituisce_nulla()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        var bagni = await mare.Client.CreaFornitoreAsync("Bagni Aurora");
        await mare.CreaAsync(new MovimentoRichiesta(
            TipoMovimento.Uscita, Gennaio10, 10m, mare.Categoria("Svago"), mare.Conto, FornitoreId: bagni.Id));
        await milano.UscitaAsync(20m, Gennaio10);

        var mese = await milano.MeseAsync(2027, 1, $"&fornitoreId={bagni.Id}");

        Assert.Empty(mese.Movimenti);
        Assert.Equal(0m, mese.TotaleUscite);
    }

    [Fact]
    public async Task Modalita_di_un_altra_abitazione_risponde_400_e_non_salva()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");

        var risposta = await milano.PostAsync(new MovimentoRichiesta(
            TipoMovimento.Uscita, Gennaio10, 10m, milano.Categoria("Casa"), mare.Conto));
        var giroconto = await milano.PostAsync(new MovimentoRichiesta(
            TipoMovimento.Giroconto, Gennaio10, 10m, null, milano.Conto, mare.Contanti));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, giroconto.StatusCode);
        Assert.Equal(0, await ConDbAsync(db => db.Movimenti.IgnoreQueryFilters().CountAsync(m => m.AbitazioneId == milano.Client.AbitazioneId)));
    }

    [Fact]
    public async Task Categoria_di_un_altra_abitazione_risponde_400()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");

        var risposta = await milano.PostAsync(new MovimentoRichiesta(
            TipoMovimento.Uscita, Gennaio10, 10m, mare.Categoria("Casa"), milano.Conto));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Movimento_di_un_altra_abitazione_risponde_404()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        var movimentoMare = await mare.UscitaAsync(10m, Gennaio10);
        var url = $"{milano.Movimenti}/{movimentoMare.Id}";

        var leggi = await milano.Client.Http.GetAsync(url);
        var modifica = await milano.Client.PutAsync(url, new MovimentoRichiesta(TipoMovimento.Uscita, Gennaio10, 1m, milano.Categoria("Casa"), milano.Conto));
        var elimina = await milano.Client.Http.DeleteAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, leggi.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, modifica.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, elimina.StatusCode);
        Assert.Single((await mare.MeseAsync(2027, 1)).Movimenti);
    }

    // movimenti — Importo nascosto del movimento, scenario "Movimento di un'altra abitazione".
    [Fact]
    public async Task Movimento_nascosto_di_un_altra_abitazione_risponde_404_senza_importo()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        var stipendio = mare.Categoria("Stipendio");
        (await mare.Client.PutAsync($"{mare.Client.Categorie}/{stipendio}",
            new Casa.Api.Anagrafiche.CategoriaRichiesta("Stipendio", TipoMovimento.Entrata, ImportoNascosto: true))).EnsureSuccessStatusCode();
        var nascosto = await mare.EntrataAsync(2100m, Gennaio10);
        Assert.True(nascosto.ImportoNascosto);

        var sullaPropriaRotta = await milano.Client.Http.GetAsync($"{milano.Movimenti}/{nascosto.Id}");
        var sullaRottaAltrui = await milano.Client.Http.GetAsync($"{mare.Movimenti}/{nascosto.Id}");

        Assert.Equal(HttpStatusCode.NotFound, sullaPropriaRotta.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, sullaRottaAltrui.StatusCode);
        foreach (var risposta in new[] { sullaPropriaRotta, sullaRottaAltrui })
        {
            var corpo = await risposta.Content.ReadAsStringAsync();
            Assert.DoesNotContain("importoNascosto", corpo);
            Assert.DoesNotContain("2100", corpo);
        }
    }

    [Fact]
    public async Task Non_membro_sulla_rotta_di_un_altra_abitazione_risponde_404()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");

        var elenco = await milano.Client.Http.GetAsync(mare.Movimenti);
        var saldi = await milano.Client.Http.GetAsync(mare.Saldi);

        Assert.Equal(HttpStatusCode.NotFound, elenco.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, saldi.StatusCode);
    }

    [Fact]
    public async Task Il_database_rifiuta_riferimenti_incrociati_anche_aggirando_l_API()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");

        var errore = await Record.ExceptionAsync(() => ConDbAsync(async db =>
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "Movimento" ("AbitazioneId", "Tipo", "Data", "Importo", "CategoriaId", "ModalitaPagamentoId", "CreatoDaUtenteId", "CreatoIl", "ModificatoIl")
                VALUES ({milano.Client.AbitazioneId}, 2, {Gennaio10}, 10, {milano.Categoria("Casa")}, {mare.Conto}, {milano.Client.UtenteId}, now(), now())
                """);
            return 0;
        }));

        Assert.IsType<Npgsql.PostgresException>(errore);
        Assert.Equal(Npgsql.PostgresErrorCodes.ForeignKeyViolation, ((Npgsql.PostgresException)errore).SqlState);
    }
}
