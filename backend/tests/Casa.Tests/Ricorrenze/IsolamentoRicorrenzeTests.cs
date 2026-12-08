using System.Net;
using System.Net.Http.Json;
using Casa.Api.Abitazioni;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.Ricorrenze;

// 4.5 — Ricorrenze visibili e modificabili solo nella loro abitazione; generazione limitata alla rotta.
public sealed class IsolamentoRicorrenzeTests(DatabaseFixture database) : RicorrenzeTestBase(database)
{
    private static readonly DateOnly Gennaio5 = new(2027, 1, 5);

    [Fact]
    public async Task Non_membro_sulla_rotta_di_un_altra_abitazione_risponde_404()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");

        var elenco = await milano.Client.Http.GetAsync(mare.Ricorrenze());
        var esegui = await milano.Client.Http.PostAsync($"{mare.Ricorrenze()}/esegui", null);

        Assert.Equal(HttpStatusCode.NotFound, elenco.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, esegui.StatusCode);
    }

    [Fact]
    public async Task Ricorrenza_di_un_altra_abitazione_risponde_404_e_non_cambia()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        var affittoMare = await mare.CreaRicorrenzaAsync(mare.Affitto(Gennaio5));
        var url = $"{milano.Ricorrenze()}/{affittoMare.Id}";

        var leggi = await milano.Client.Http.GetAsync(url);
        var salta = await milano.AzioneAsync(affittoMare.Id, "salta");
        var sospendi = await milano.AzioneAsync(affittoMare.Id, "sospendi");
        var modifica = await milano.Client.PutAsync(url, milano.Affitto(Gennaio5, 1m));
        var elimina = await milano.Client.Http.DeleteAsync(url);

        Assert.All([leggi, salta, sospendi, modifica, elimina], r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        var dopo = await mare.RicorrenzaAsync(affittoMare.Id);
        Assert.Equal(affittoMare.ProssimaData, dopo.ProssimaData);
        Assert.True(dopo.Attiva);
        Assert.Equal(750m, dopo.Importo);
    }

    [Fact]
    public async Task Categoria_o_modalita_di_un_altra_abitazione_risponde_400_e_non_salva()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");

        var categoria = await milano.Client.PostAsync(milano.Ricorrenze(), milano.Affitto(Gennaio5) with { CategoriaId = mare.Categoria("Casa") });
        var modalita = await milano.Client.PostAsync(milano.Ricorrenze(), milano.Affitto(Gennaio5) with { ModalitaPagamentoId = mare.Conto });

        Assert.Equal(HttpStatusCode.BadRequest, categoria.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, modalita.StatusCode);
        Assert.Equal(0, await ConDbAsync(db => db.MovimentiRicorrenti.IgnoreQueryFilters()
            .CountAsync(r => r.AbitazioneId == milano.Client.AbitazioneId)));
    }

    [Fact]
    public async Task Generazione_limitata_all_abitazione_della_rotta()
    {
        var milano = await NuovaCasaAsync("Mario");
        var nuova = await milano.Client.PostAsync("/api/v1/abitazioni", new AbitazioneRichiesta("Casa al mare"));
        nuova.EnsureSuccessStatusCode();
        var mareId = (await nuova.Content.ReadFromJsonAsync<AbitazioneDto>(ClientAnagrafiche.Json))!.Id;
        var mare = await CaricaAsync(await ClientAnagrafiche.PerAbitazioneAsync(milano.Client.Http, mareId));
        await milano.CreaRicorrenzaAsync(milano.Affitto(Gennaio5));
        var affittoMare = await mare.CreaRicorrenzaAsync(mare.Affitto(Gennaio5, 300m));
        Oggi(new DateOnly(2027, 1, 10));

        var esecuzione = await milano.EseguiAsync();

        Assert.Equal(1, esecuzione.MovimentiCreati);
        Assert.Single((await milano.MeseAsync(2027, 1)).Movimenti);
        Assert.Empty((await mare.MeseAsync(2027, 1)).Movimenti);
        Assert.Equal(Gennaio5, (await mare.RicorrenzaAsync(affittoMare.Id)).ProssimaData);
    }

    [Fact]
    public async Task Movimento_generato_di_un_altra_abitazione_risponde_404()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        await mare.CreaRicorrenzaAsync(mare.Affitto(Gennaio5));
        Oggi(new DateOnly(2027, 1, 10));
        await mare.EseguiAsync();
        var generato = Assert.Single((await mare.MeseAsync(2027, 1)).Movimenti);

        var risposta = await milano.Client.Http.GetAsync($"{milano.Movimenti}/{generato.Id}");

        Assert.Equal(HttpStatusCode.NotFound, risposta.StatusCode);
    }
}
