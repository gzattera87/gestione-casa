using System.Net;
using Casa.Api.Anagrafiche;
using Casa.Domain;
using Casa.Tests.Infrastruttura;

namespace Casa.Tests.Movimenti;

// 4.5 — Eliminazione categoria usata → disattivata (verifica d'uso reale sui movimenti)
public sealed class UsoNeiMovimentiTests(DatabaseFixture database) : MovimentiTestBase(database)
{
    [Fact]
    public async Task Eliminazione_categoria_usata_la_disattiva_e_i_movimenti_la_mostrano_ancora()
    {
        var casa = await NuovaCasaAsync();
        await casa.UscitaAsync(9m, Gennaio10, "Salute");

        var risposta = await casa.Client.Http.DeleteAsync($"{casa.Client.Categorie}/{casa.Categoria("Salute")}");

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.DoesNotContain(await casa.Client.CategorieAsync(), c => c.Nome == "Salute");
        Assert.Contains(await casa.Client.CategorieAsync("?includiInattive=true"), c => c.Nome == "Salute" && !c.Attiva);
        Assert.Equal("Salute", (await casa.MeseAsync(2027, 1)).Movimenti.Single().CategoriaNome);
    }

    [Fact]
    public async Task Categoria_usata_non_cambia_tipo()
    {
        var casa = await NuovaCasaAsync();
        await casa.UscitaAsync(9m, Gennaio10, "Salute");

        var risposta = await casa.Client.PutAsync($"{casa.Client.Categorie}/{casa.Categoria("Salute")}",
            new CategoriaRichiesta("Salute", TipoMovimento.Entrata));

        Assert.Equal(HttpStatusCode.Conflict, risposta.StatusCode);
    }

    [Fact]
    public async Task Eliminazione_modalita_usata_come_destinazione_la_disattiva()
    {
        var casa = await NuovaCasaAsync();
        await casa.GirocontoAsync(50m, Gennaio10, casa.Conto, casa.Contanti);

        var risposta = await casa.Client.Http.DeleteAsync($"{casa.Client.Modalita}/{casa.Contanti}");

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.Contains(await casa.Client.ModalitaAsync("?includiInattive=true"), m => m.Id == casa.Contanti && !m.Attiva);
    }

    [Fact]
    public async Task Categoria_mai_usata_si_cancella_ancora()
    {
        var casa = await NuovaCasaAsync();

        await casa.Client.Http.DeleteAsync($"{casa.Client.Categorie}/{casa.Categoria("Salute")}");

        Assert.DoesNotContain(await casa.Client.CategorieAsync("?includiInattive=true"), c => c.Nome == "Salute");
    }

    [Fact]
    public async Task Categoria_di_tipo_Giroconto_e_rifiutata()
    {
        var casa = await NuovaCasaAsync();

        var risposta = await casa.Client.PostAsync(casa.Client.Categorie, new CategoriaRichiesta("Trasferimenti", TipoMovimento.Giroconto));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }
}
