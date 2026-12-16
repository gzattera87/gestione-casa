using System.Net;
using System.Net.Http.Json;
using Casa.Api.Abitazioni;
using Casa.Api.Anagrafiche;
using Casa.Api.Utenze;
using Casa.Domain;
using Casa.Tests.Bollette;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;

namespace Casa.Tests.Anagrafiche;

// categorie-utenza — Gestione, disattivazione invece di cancellazione, isolamento.
public sealed class CategorieUtenzaTests(DatabaseFixture database) : MovimentiTestBase(database)
{
    [Fact]
    public async Task Creazione_la_salva_attiva_in_ordine_di_nome_e_separata_dalle_categorie_dei_movimenti()
    {
        var casa = await NuovaCasaAsync();

        var risposta = await casa.Client.PostAsync(casa.Client.CategorieUtenza, new CategoriaUtenzaRichiesta("  Servizi "));

        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        var creata = (await risposta.Content.ReadFromJsonAsync<CategoriaUtenzaDto>(ClientAnagrafiche.Json))!;
        Assert.True(creata.Id > 0);
        Assert.Equal(("Servizi", true), (creata.Nome, creata.Attiva));
        Assert.Equal($"{casa.Client.CategorieUtenza}/{creata.Id}", risposta.Headers.Location?.ToString());
        Assert.Equal(["Servizi", "Spesa energetica"], (await casa.Client.CategorieUtenzaAsync()).Select(c => c.Nome));
        Assert.DoesNotContain(await casa.Client.CategorieAsync(), c => c.Nome == "Servizi");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx")]
    public async Task Nome_mancante_o_troppo_lungo_risponde_400_sul_campo_nome(string nome)
    {
        var casa = await NuovaCasaAsync();

        var risposta = await casa.Client.PostAsync(casa.Client.CategorieUtenza, new CategoriaUtenzaRichiesta(nome));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        Assert.Contains("\"nome\"", await risposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Nome_duplicato_senza_distinzione_di_maiuscole_risponde_409()
    {
        var casa = await NuovaCasaAsync();
        var servizi = await casa.Client.CreaCategoriaUtenzaAsync("Servizi");

        var crea = await casa.Client.PostAsync(casa.Client.CategorieUtenza, new CategoriaUtenzaRichiesta("spesa energetica"));
        var rinomina = await casa.Client.PutAsync(
            $"{casa.Client.CategorieUtenza}/{servizi.Id}", new CategoriaUtenzaRichiesta("SPESA ENERGETICA"));

        Assert.Equal(HttpStatusCode.Conflict, crea.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, rinomina.StatusCode);
    }

    [Fact]
    public async Task Eliminazione_di_una_categoria_mai_assegnata_la_cancella()
    {
        var casa = await NuovaCasaAsync();
        var servizi = await casa.Client.CreaCategoriaUtenzaAsync("Servizi");

        var risposta = await casa.Client.Http.DeleteAsync($"{casa.Client.CategorieUtenza}/{servizi.Id}");

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await casa.Client.Http.GetAsync($"{casa.Client.CategorieUtenza}/{servizi.Id}")).StatusCode);
    }

    [Fact]
    public async Task Eliminazione_di_una_categoria_assegnata_la_disattiva_e_si_puo_riattivare()
    {
        var casa = await NuovaCasaAsync();
        var energia = Assert.Single(await casa.Client.CategorieUtenzaAsync());
        var luce = await casa.CreaUtenzaAsync(new UtenzaRichiesta("Luce casa", TipoUtenza.Luce, CategoriaUtenzaId: energia.Id));
        var url = $"{casa.Client.CategorieUtenza}/{energia.Id}";

        var risposta = await casa.Client.Http.DeleteAsync(url);

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.False((await risposta.Content.ReadFromJsonAsync<CategoriaUtenzaDto>(ClientAnagrafiche.Json))!.Attiva);
        Assert.Empty(await casa.Client.CategorieUtenzaAsync());
        Assert.Single(await casa.Client.CategorieUtenzaAsync("?includiInattive=true"));
        var utenza = await casa.Client.Http.GetFromJsonAsync<UtenzaDto>($"{casa.Utenze()}/{luce.Id}", ClientAnagrafiche.Json);
        Assert.Equal((energia.Id, "Spesa energetica"), (utenza!.CategoriaUtenzaId, utenza.CategoriaUtenzaNome));

        var riattivata = await casa.Client.PutAsync(url, new CategoriaUtenzaRichiesta("Spesa energetica", Attiva: true));

        Assert.Equal(HttpStatusCode.OK, riattivata.StatusCode);
        Assert.Single(await casa.Client.CategorieUtenzaAsync());
    }

    [Fact]
    public async Task Utente_non_membro_o_categoria_di_un_altra_abitazione_rispondono_404()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        var categoriaMare = await mare.Client.CreaCategoriaUtenzaAsync("Bagni");
        var url = $"{milano.Client.CategorieUtenza}/{categoriaMare.Id}";

        var elenco = await milano.Client.Http.GetAsync(mare.Client.CategorieUtenza);
        var crea = await milano.Client.PostAsync(mare.Client.CategorieUtenza, new CategoriaUtenzaRichiesta("Intrusa"));
        var leggi = await milano.Client.Http.GetAsync(url);
        var modifica = await milano.Client.PutAsync(url, new CategoriaUtenzaRichiesta("Rubata"));
        var elimina = await milano.Client.Http.DeleteAsync(url);

        Assert.All([elenco, crea, leggi, modifica, elimina], r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Equal(["Bagni", "Spesa energetica"], (await mare.Client.CategorieUtenzaAsync()).Select(c => c.Nome));
    }
}
