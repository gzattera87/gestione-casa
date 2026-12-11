using System.Net;
using System.Net.Http.Json;
using Casa.Api.DareAvere;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.DareAvere;

/// <summary>La famiglia di Mario e Anna con le API dare/avere.</summary>
public abstract class DareAvereTestBase(DatabaseFixture database) : VisibilitaEntrateTestBase(database)
{
    protected static readonly DateOnly Febbraio5 = new(2027, 2, 5);
    protected static readonly DateOnly Febbraio10 = new(2027, 2, 10);

    protected static string Url(CasaDiProva casa, string risorsa = "") =>
        $"/api/v1/abitazioni/{casa.Client.AbitazioneId}/dare-avere{risorsa}";

    protected static async Task<T> LeggiAsync<T>(HttpResponseMessage risposta) =>
        (await risposta.Content.ReadFromJsonAsync<T>(ClientAnagrafiche.Json))!;

    protected static async Task<VoceDareAvereDto> CreaVoceAsync(
        CasaDiProva casa,
        TipoVoceDareAvere tipo,
        string controparte,
        decimal importo,
        DateOnly? data = null,
        string? descrizione = null)
    {
        var risposta = await casa.Client.PostAsync(
            Url(casa), new VoceDareAvereRichiesta(tipo, controparte, importo, data ?? Febbraio5, descrizione));
        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        return await LeggiAsync<VoceDareAvereDto>(risposta);
    }

    protected static async Task<ElencoDareAvereDto> ElencoAsync(CasaDiProva casa, string query = "") =>
        (await casa.Client.Http.GetFromJsonAsync<ElencoDareAvereDto>(Url(casa) + query, ClientAnagrafiche.Json))!;

    protected static Task<HttpResponseMessage> SaldaAsync(CasaDiProva casa, int id, int modalitaId, DateOnly? data = null) =>
        casa.Client.PostAsync(Url(casa, $"/{id}/saldo"), new SaldoRichiesta(data ?? Febbraio10, modalitaId));

    protected static Task<HttpResponseMessage> ImpostaCategorieAsync(CasaDiProva casa, int? debiti, int? crediti) =>
        casa.Client.PutAsync(Url(casa, "/impostazioni"), new ImpostazioniDareAvereRichiesta(debiti, crediti));

    /// <summary>Crea "Prestiti" e "Rimborsi ricevuti" e le configura.</summary>
    protected static async Task<(int Prestiti, int Rimborsi)> ConfiguraAsync(CasaDiProva admin)
    {
        var prestiti = await admin.Client.CreaCategoriaAsync("Prestiti");
        var rimborsi = await admin.Client.CreaCategoriaAsync("Rimborsi ricevuti", TipoMovimento.Entrata);
        var risposta = await ImpostaCategorieAsync(admin, prestiti.Id, rimborsi.Id);
        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        return (prestiti.Id, rimborsi.Id);
    }

    protected static async Task EliminaCategoriaAsync(CasaDiProva casa, int id) =>
        (await casa.Client.Http.DeleteAsync($"{casa.Client.Categorie}/{id}")).EnsureSuccessStatusCode();

    protected static async Task ErroreSulCampoAsync(HttpResponseMessage risposta, string campo)
    {
        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        var problema = await LeggiAsync<HttpValidationProblemDetails>(risposta);
        Assert.Contains(campo, problema.Errors.Keys);
    }

    /// <summary>Movimenti della casa, comprese le entrate di altri.</summary>
    protected Task<int> NumeroMovimentiAsync(CasaDiProva casa) =>
        ConDbAsync(db => db.Movimenti.IgnoreQueryFilters()
            .CountAsync(m => m.AbitazioneId == casa.Client.AbitazioneId));
}
