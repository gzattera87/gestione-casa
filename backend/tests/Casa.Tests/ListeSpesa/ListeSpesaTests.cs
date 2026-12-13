using System.Net;
using Casa.Api.ListaSpesa;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Casa.Tests.ListeSpesa;

// lista-spesa — Liste dell'abitazione, elenco con conteggi e isolamento.
public sealed class ListeSpesaTests(DatabaseFixture database) : ListeSpesaTestBase(database)
{
    [Fact]
    public void Le_rotte_delle_liste_sono_registrate()
    {
        const string Base = "/api/v1/abitazioni/{abitazioneId:int}/liste-spesa";
        var rotte = Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .SelectMany(e => e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods
                .Select(m => $"{m} {e.RoutePattern.RawText!.TrimEnd('/')}") ?? [])
            .Where(r => r.Contains("liste-spesa"))
            .Order(StringComparer.Ordinal)
            .ToList();

        string[] attese =
        [
            $"DELETE {Base}/{{listaId:int}}",
            $"DELETE {Base}/{{listaId:int}}/articoli/acquistati",
            $"DELETE {Base}/{{listaId:int}}/articoli/{{id:int}}",
            $"GET {Base}",
            $"GET {Base}/{{listaId:int}}",
            $"POST {Base}",
            $"POST {Base}/{{listaId:int}}/articoli",
            $"PUT {Base}/{{listaId:int}}",
            $"PUT {Base}/{{listaId:int}}/articoli/{{id:int}}",
            $"PUT {Base}/{{listaId:int}}/articoli/{{id:int}}/acquistato",
        ];
        Assert.Equal(attese.Order(StringComparer.Ordinal), rotte);
    }

    [Fact]
    public async Task Una_lista_nuova_e_vista_da_tutti_i_membri()
    {
        var (mario, anna) = await NuovaCoppiaAsync();

        var lista = await CreaListaAsync(mario, "  Supermercato  ");

        Assert.True(lista.Id > 0);
        Assert.Equal("Supermercato", lista.Nome);
        Assert.Equal(lista, Assert.Single(await ElencoAsync(anna)));
    }

    [Fact]
    public async Task L_elenco_e_ordinato_per_nome_con_i_conteggi()
    {
        var (mario, _) = await NuovaCoppiaAsync();
        var supermercato = await CreaListaAsync(mario, "Supermercato");
        await CreaListaAsync(mario, "ferramenta");
        for (var i = 1; i <= 5; i++)
        {
            var articolo = await CreaArticoloAsync(mario, supermercato.Id, $"Articolo {i}");
            if (i <= 2)
            {
                (await SpuntaAsync(mario, supermercato.Id, articolo.Id)).EnsureSuccessStatusCode();
            }
        }

        var elenco = await ElencoAsync(mario);

        Assert.Equal(["ferramenta", "Supermercato"], elenco.Select(l => l.Nome));
        Assert.Equal((0, 0), (elenco[0].DaAcquistare, elenco[0].Totale));
        Assert.Equal((3, 5), (elenco[1].DaAcquistare, elenco[1].Totale));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Un nome di lista decisamente troppo lungo per passare")]
    public async Task Nome_non_valido_e_rifiutato(string nome)
    {
        var (mario, _) = await NuovaCoppiaAsync();

        var risposta = await mario.Client.PostAsync(Url(mario), new ListaSpesaRichiesta(nome));

        await ErroreSulCampoAsync(risposta, "nome");
    }

    [Fact]
    public async Task Nome_duplicato_in_creazione_e_rinomina_e_rifiutato()
    {
        var (mario, anna) = await NuovaCoppiaAsync();
        await CreaListaAsync(mario, "Supermercato");
        var ferramenta = await CreaListaAsync(mario, "Ferramenta");

        var creazione = await anna.Client.PostAsync(Url(anna), new ListaSpesaRichiesta("supermercato "));
        var rinomina = await anna.Client.PutAsync(Url(anna, $"/{ferramenta.Id}"), new ListaSpesaRichiesta("SUPERMERCATO"));

        await ConflittoAsync(creazione, "Esiste già una lista con questo nome.");
        await ConflittoAsync(rinomina, "Esiste già una lista con questo nome.");
        Assert.Equal(["Ferramenta", "Supermercato"], (await ElencoAsync(mario)).Select(l => l.Nome));
    }

    [Fact]
    public async Task Un_membro_rinomina_ed_elimina_una_lista_con_i_suoi_articoli()
    {
        var (mario, anna) = await NuovaCoppiaAsync();
        var lista = await CreaListaAsync(mario, "Ferramenta");
        for (var i = 1; i <= 4; i++)
        {
            await CreaArticoloAsync(mario, lista.Id, $"Articolo {i}");
        }

        var rinomina = await anna.Client.PutAsync(Url(anna, $"/{lista.Id}"), new ListaSpesaRichiesta("ferramenta"));
        Assert.Equal(HttpStatusCode.OK, rinomina.StatusCode);
        Assert.Equal(
            new ListaSpesaRiepilogoDto(lista.Id, "ferramenta", 4, 4),
            await LeggiAsync<ListaSpesaRiepilogoDto>(rinomina));

        var eliminazione = await anna.Client.Http.DeleteAsync(Url(anna, $"/{lista.Id}"));

        Assert.Equal(HttpStatusCode.NoContent, eliminazione.StatusCode);
        Assert.Empty(await ElencoAsync(mario));
        Assert.Equal(0, await ConDbAsync(db => Task.FromResult(
            db.ArticoliSpesa.IgnoreQueryFilters().Count(a => a.ListaSpesaId == lista.Id))));
    }

    [Fact]
    public async Task Chi_non_e_membro_riceve_404_su_tutte_le_rotte()
    {
        var (mario, _) = await NuovaCoppiaAsync();
        var lista = await CreaListaAsync(mario);
        var latte = await CreaArticoloAsync(mario, lista.Id, "Latte");
        var estraneo = await NuovaCasaAsync("Luca");
        var http = estraneo.Client.Http;
        var articolo = $"/{lista.Id}/articoli/{latte.Id}";

        HttpResponseMessage[] risposte =
        [
            await http.GetAsync(Url(mario)),
            await estraneo.Client.PostAsync(Url(mario), new ListaSpesaRichiesta("Intrusa")),
            await http.GetAsync(Url(mario, $"/{lista.Id}")),
            await estraneo.Client.PutAsync(Url(mario, $"/{lista.Id}"), new ListaSpesaRichiesta("Altra")),
            await http.DeleteAsync(Url(mario, $"/{lista.Id}")),
            await estraneo.Client.PostAsync(Url(mario, $"/{lista.Id}/articoli"), new ArticoloSpesaRichiesta("Pane")),
            await estraneo.Client.PutAsync(Url(mario, articolo), new ArticoloSpesaRichiesta("Pane")),
            await http.DeleteAsync(Url(mario, articolo)),
            await estraneo.Client.PutAsync(Url(mario, $"{articolo}/acquistato"), new AcquistatoRichiesta(true)),
            await http.DeleteAsync(Url(mario, $"/{lista.Id}/articoli/acquistati")),
        ];

        Assert.All(risposte, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Equal("Supermercato", Assert.Single(await ElencoAsync(mario)).Nome);
        Assert.Equal(latte, Assert.Single((await ListaAsync(mario, lista.Id)).Articoli));
    }

    [Fact]
    public async Task La_lista_di_un_altra_abitazione_non_esiste()
    {
        var (mario, _) = await NuovaCoppiaAsync();
        var lista = await CreaListaAsync(mario);
        await CreaArticoloAsync(mario, lista.Id, "Latte");
        var alMare = await NuovaCasaAsync("Luca");
        var http = alMare.Client.Http;

        HttpResponseMessage[] risposte =
        [
            await http.GetAsync(Url(alMare, $"/{lista.Id}")),
            await alMare.Client.PutAsync(Url(alMare, $"/{lista.Id}"), new ListaSpesaRichiesta("Altra")),
            await http.DeleteAsync(Url(alMare, $"/{lista.Id}")),
        ];

        Assert.All(risposte, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Empty(await ElencoAsync(alMare));
        var rimasta = Assert.Single(await ElencoAsync(mario));
        Assert.Equal(new ListaSpesaRiepilogoDto(lista.Id, "Supermercato", 1, 1), rimasta);
    }
}
