using System.Net;
using Casa.Api.Anagrafiche;
using Casa.Domain;
using Casa.Tests.Infrastruttura;

namespace Casa.Tests.Anagrafiche;

// 4.5 — Isolamento: dati di un'altra abitazione → 404; non membro → 404
public sealed class IsolamentoAnagraficheTests(DatabaseFixture database) : ApiTestBase(database)
{
    private async Task<(ClientAnagrafiche Milano, ClientAnagrafiche Mare)> DueAbitazioniAsync() => (
        await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid(), nome: "Anna"))
        , await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid(), nome: "Mario")));

    [Fact]
    public async Task Categoria_di_un_altra_abitazione_risponde_404()
    {
        var (milano, mare) = await DueAbitazioniAsync();
        var categoriaMare = (await mare.CategorieAsync())[0];
        var url = $"{milano.Categorie}/{categoriaMare.Id}";

        var leggi = await milano.Http.GetAsync(url);
        var modifica = await milano.PutAsync(url, new CategoriaRichiesta("Rubata", categoriaMare.Tipo));
        var elimina = await milano.Http.DeleteAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, leggi.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, modifica.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, elimina.StatusCode);
        Assert.Contains(await mare.CategorieAsync(), c => c.Id == categoriaMare.Id && c.Nome == categoriaMare.Nome);
    }

    [Fact]
    public async Task Modalita_di_un_altra_abitazione_risponde_404()
    {
        var (milano, mare) = await DueAbitazioniAsync();
        var modalitaMare = (await mare.ModalitaAsync())[0];
        var url = $"{milano.Modalita}/{modalitaMare.Id}";

        var modifica = await milano.PutAsync(url, new ModalitaPagamentoRichiesta("Rubata", modalitaMare.Tipo));
        var predefinita = await milano.Http.PostAsync($"{url}/predefinita", null);
        var elimina = await milano.Http.DeleteAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, modifica.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, predefinita.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, elimina.StatusCode);
    }

    [Fact]
    public async Task Non_membro_sulla_rotta_di_un_altra_abitazione_risponde_404()
    {
        var (milano, mare) = await DueAbitazioniAsync();

        var categorie = await milano.Http.GetAsync(mare.Categorie);
        var modalita = await milano.Http.GetAsync(mare.Modalita);
        var crea = await milano.PostAsync(mare.Categorie, new CategoriaRichiesta("Intrusa", TipoMovimento.Uscita));

        Assert.Equal(HttpStatusCode.NotFound, categorie.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, modalita.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, crea.StatusCode);
    }

    [Fact]
    public async Task Conto_di_addebito_di_un_altra_abitazione_risponde_400()
    {
        var (milano, mare) = await DueAbitazioniAsync();
        var contoMare = (await mare.ModalitaAsync()).Single(m => m.Tipo == TipoModalita.Conto);

        var risposta = await milano.PostAsync(milano.Modalita, new ModalitaPagamentoRichiesta("Carta", TipoModalita.Carta, ContoAddebitoId: contoMare.Id));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Riordino_con_categorie_di_un_altra_abitazione_risponde_400()
    {
        var (milano, mare) = await DueAbitazioniAsync();
        var categoriaMare = (await mare.CategorieAsync())[0];

        var risposta = await milano.PutAsync($"{milano.Categorie}/ordine", new[] { new VoceOrdine(categoriaMare.Id, 5) });

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }
}
