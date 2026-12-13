using System.Net;
using System.Net.Http.Json;
using Casa.Api.ListaSpesa;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Dashboard;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Casa.Tests.ListeSpesa;

/// <summary>La casa di Mario con Anna membro (non amministratrice) e le API delle liste della spesa.</summary>
public abstract class ListeSpesaTestBase(DatabaseFixture database) : DashboardTestBase(database)
{
    protected static string Url(CasaDiProva casa, string risorsa = "") => Url(casa.Client.AbitazioneId, risorsa);

    protected static string Url(int abitazioneId, string risorsa = "") =>
        $"/api/v1/abitazioni/{abitazioneId}/liste-spesa{risorsa}";

    protected async Task<(CasaDiProva Mario, CasaDiProva Anna)> NuovaCoppiaAsync()
    {
        var mario = await NuovaCasaAsync("Mario");
        var anna = await AggiungiMembroAsync(mario, "Anna");
        var annaInCasa = await ClientAnagrafiche.PerAbitazioneAsync(anna.Http, mario.Client.AbitazioneId);
        return (mario, await CaricaAsync(annaInCasa));
    }

    protected static async Task<T> LeggiAsync<T>(HttpResponseMessage risposta) =>
        (await risposta.Content.ReadFromJsonAsync<T>(ClientAnagrafiche.Json))!;

    protected static async Task<ListaSpesaRiepilogoDto> CreaListaAsync(CasaDiProva casa, string nome = "Supermercato")
    {
        var risposta = await casa.Client.PostAsync(Url(casa), new ListaSpesaRichiesta(nome));
        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        return await LeggiAsync<ListaSpesaRiepilogoDto>(risposta);
    }

    protected static async Task<List<ListaSpesaRiepilogoDto>> ElencoAsync(CasaDiProva casa) =>
        (await casa.Client.Http.GetFromJsonAsync<List<ListaSpesaRiepilogoDto>>(Url(casa), ClientAnagrafiche.Json))!;

    protected static async Task<ListaSpesaDto> ListaAsync(CasaDiProva casa, int listaId) =>
        (await casa.Client.Http.GetFromJsonAsync<ListaSpesaDto>(Url(casa, $"/{listaId}"), ClientAnagrafiche.Json))!;

    protected static Task<HttpResponseMessage> AggiungiAsync(
        CasaDiProva casa, int listaId, string nome, string? quantita = null, string? nota = null) =>
        casa.Client.PostAsync(Url(casa, $"/{listaId}/articoli"), new ArticoloSpesaRichiesta(nome, quantita, nota));

    protected static async Task<ArticoloSpesaDto> CreaArticoloAsync(
        CasaDiProva casa, int listaId, string nome, string? quantita = null, string? nota = null)
    {
        var risposta = await AggiungiAsync(casa, listaId, nome, quantita, nota);
        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        return await LeggiAsync<ArticoloSpesaDto>(risposta);
    }

    protected static Task<HttpResponseMessage> SpuntaAsync(
        CasaDiProva casa, int listaId, int id, bool acquistato = true) =>
        casa.Client.PutAsync(Url(casa, $"/{listaId}/articoli/{id}/acquistato"), new AcquistatoRichiesta(acquistato));

    protected static async Task ErroreSulCampoAsync(HttpResponseMessage risposta, string campo)
    {
        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        var problema = await LeggiAsync<HttpValidationProblemDetails>(risposta);
        Assert.Contains(campo, problema.Errors.Keys);
    }

    protected static async Task ConflittoAsync(HttpResponseMessage risposta, string dettaglio)
    {
        Assert.Equal(HttpStatusCode.Conflict, risposta.StatusCode);
        Assert.Equal(dettaglio, (await LeggiAsync<ProblemDetails>(risposta)).Detail);
    }
}
