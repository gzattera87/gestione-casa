using System.Net;
using System.Net.Http.Json;
using Casa.Api.DareAvere;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;

namespace Casa.Tests.DareAvere;

// dare-avere — Registrazione, voci personali, elenco con totali, modifica ed eliminazione, controparti.
public sealed class VociDareAvereTests(DatabaseFixture database) : DareAvereTestBase(database)
{
    [Fact]
    public async Task Una_voce_nuova_e_aperta_con_i_dati_indicati()
    {
        var famiglia = await NuovaFamigliaAsync();

        var voce = await CreaVoceAsync(famiglia.Mario, TipoVoceDareAvere.Credito, "  Luca  ", 35m, descrizione: "Cena pizzeria");

        Assert.True(voce.Id > 0);
        Assert.Equal("Luca", voce.Controparte);
        Assert.Equal(35m, voce.Importo);
        Assert.Equal("Cena pizzeria", voce.Descrizione);
        Assert.False(voce.Saldata);
        Assert.Null(voce.DataSaldo);
        Assert.Null(voce.MovimentoId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1.005)]
    public async Task Importo_non_valido_e_rifiutato(double importo)
    {
        var famiglia = await NuovaFamigliaAsync();

        var risposta = await famiglia.Mario.Client.PostAsync(
            Url(famiglia.Mario), new VoceDareAvereRichiesta(TipoVoceDareAvere.Debito, "Paolo", (decimal)importo, Febbraio5));

        await ErroreSulCampoAsync(risposta, "importo");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Controparte_mancante_e_rifiutata(string controparte)
    {
        var famiglia = await NuovaFamigliaAsync();

        var risposta = await famiglia.Mario.Client.PostAsync(
            Url(famiglia.Mario), new VoceDareAvereRichiesta(TipoVoceDareAvere.Debito, controparte, 10m, Febbraio5));

        await ErroreSulCampoAsync(risposta, "controparte");
    }

    [Fact]
    public async Task Elenco_filtra_per_stato_con_i_totali_delle_voci_aperte()
    {
        var famiglia = await NuovaFamigliaAsync();
        var mario = famiglia.Mario;
        await ConfiguraAsync(mario);
        await CreaVoceAsync(mario, TipoVoceDareAvere.Credito, "Luca", 35m, new DateOnly(2027, 2, 1));
        await CreaVoceAsync(mario, TipoVoceDareAvere.Credito, "Sara", 20m, new DateOnly(2027, 2, 3));
        await CreaVoceAsync(mario, TipoVoceDareAvere.Debito, "Paolo", 50m, new DateOnly(2027, 2, 2));
        var saldata = await CreaVoceAsync(mario, TipoVoceDareAvere.Credito, "Gino", 100m);
        (await SaldaAsync(mario, saldata.Id, mario.Contanti)).EnsureSuccessStatusCode();
        var attesi = new TotaliDareAvereDto(50m, 55m, 5m);

        var aperte = await ElencoAsync(mario);
        var saldate = await ElencoAsync(mario, "?stato=saldate");
        var tutte = await ElencoAsync(mario, "?stato=tutte");

        Assert.Equal(["Sara", "Paolo", "Luca"], aperte.Voci.Select(v => v.Controparte));
        Assert.Equal(attesi, aperte.Totali);
        var voce = Assert.Single(saldate.Voci);
        Assert.Equal("Gino", voce.Controparte);
        Assert.Equal(Febbraio10, voce.DataSaldo);
        Assert.Equal("Contanti", voce.ModalitaSaldoNome);
        Assert.Equal(attesi, saldate.Totali);
        Assert.Equal(4, tutte.Voci.Count);
        Assert.Equal(attesi, tutte.Totali);
    }

    [Fact]
    public async Task Le_voci_di_un_altro_membro_non_si_vedono_e_non_si_toccano()
    {
        var famiglia = await NuovaFamigliaAsync();
        await ConfiguraAsync(famiglia.Mario);
        var voce = await CreaVoceAsync(famiglia.Mario, TipoVoceDareAvere.Debito, "Paolo", 50m);
        var anna = famiglia.Anna;
        var url = Url(anna, $"/{voce.Id}");

        var elenco = await ElencoAsync(anna, "?stato=tutte");
        Assert.Empty(elenco.Voci);
        Assert.Equal(new TotaliDareAvereDto(0, 0, 0), elenco.Totali);
        HttpResponseMessage[] risposte =
        [
            await anna.Client.Http.GetAsync(url),
            await anna.Client.PutAsync(url, new VoceDareAvereRichiesta(TipoVoceDareAvere.Debito, "Altro", 1m, Febbraio5)),
            await SaldaAsync(anna, voce.Id, anna.Contanti),
            await anna.Client.Http.DeleteAsync($"{url}/saldo"),
            await anna.Client.Http.DeleteAsync(url),
        ];

        Assert.All(risposte, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        var invariata = Assert.Single((await ElencoAsync(famiglia.Mario)).Voci);
        Assert.Equal("Paolo", invariata.Controparte);
        Assert.Equal(50m, invariata.Importo);
        Assert.Equal(0, await NumeroMovimentiAsync(famiglia.Mario));
    }

    [Fact]
    public async Task Chi_non_e_membro_riceve_404()
    {
        var famiglia = await NuovaFamigliaAsync();
        var estraneo = await NuovaCasaAsync("Estraneo");

        var risposta = await estraneo.Client.Http.GetAsync(Url(famiglia.Mario));

        Assert.Equal(HttpStatusCode.NotFound, risposta.StatusCode);
    }

    [Fact]
    public async Task Il_proprietario_modifica_ed_elimina_una_voce_aperta()
    {
        var famiglia = await NuovaFamigliaAsync();
        var mario = famiglia.Mario;
        var voce = await CreaVoceAsync(mario, TipoVoceDareAvere.Credito, "Luca", 35m);

        var risposta = await mario.Client.PutAsync(
            Url(mario, $"/{voce.Id}"), new VoceDareAvereRichiesta(TipoVoceDareAvere.Credito, "Luca", 32.50m, Febbraio5));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.Equal(32.50m, (await LeggiAsync<VoceDareAvereDto>(risposta)).Importo);
        Assert.Equal(HttpStatusCode.NoContent, (await mario.Client.Http.DeleteAsync(Url(mario, $"/{voce.Id}"))).StatusCode);
        Assert.Empty((await ElencoAsync(mario, "?stato=tutte")).Voci);
    }

    [Fact]
    public async Task Una_voce_saldata_non_si_modifica_ed_eliminandola_va_via_il_movimento()
    {
        var famiglia = await NuovaFamigliaAsync();
        var mario = famiglia.Mario;
        await ConfiguraAsync(mario);
        var voce = await CreaVoceAsync(mario, TipoVoceDareAvere.Debito, "Paolo", 50m);
        (await SaldaAsync(mario, voce.Id, mario.Contanti)).EnsureSuccessStatusCode();

        var modifica = await mario.Client.PutAsync(
            Url(mario, $"/{voce.Id}"), new VoceDareAvereRichiesta(TipoVoceDareAvere.Debito, "Paolo", 1m, Febbraio5));
        var eliminazione = await mario.Client.Http.DeleteAsync(Url(mario, $"/{voce.Id}"));

        Assert.Equal(HttpStatusCode.Conflict, modifica.StatusCode);
        Assert.Contains("annulla prima il saldo", await modifica.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NoContent, eliminazione.StatusCode);
        Assert.Equal(0, await NumeroMovimentiAsync(mario));
    }

    [Fact]
    public async Task Le_controparti_suggerite_sono_distinte_e_solo_proprie()
    {
        var famiglia = await NuovaFamigliaAsync();
        var mario = famiglia.Mario;
        await CreaVoceAsync(mario, TipoVoceDareAvere.Credito, "luca", 1m, new DateOnly(2027, 1, 1));
        await CreaVoceAsync(mario, TipoVoceDareAvere.Credito, "Luca", 2m, new DateOnly(2027, 2, 1));
        await CreaVoceAsync(mario, TipoVoceDareAvere.Debito, "Lucia", 3m);
        await CreaVoceAsync(mario, TipoVoceDareAvere.Debito, "Paolo", 4m);
        await CreaVoceAsync(famiglia.Anna, TipoVoceDareAvere.Debito, "Ludovico", 5m);

        var suggerite = await mario.Client.Http.GetFromJsonAsync<List<string>>(
            Url(mario, "/controparti?testo=LU"), ClientAnagrafiche.Json);

        Assert.Equal(["Luca", "Lucia"], suggerite);
    }

    [Fact]
    public async Task Le_controparti_suggerite_sono_al_massimo_dieci()
    {
        var famiglia = await NuovaFamigliaAsync();
        for (var i = 0; i < 12; i++)
        {
            await CreaVoceAsync(famiglia.Mario, TipoVoceDareAvere.Credito, $"Amico {i:00}", 1m);
        }

        var suggerite = await famiglia.Mario.Client.Http.GetFromJsonAsync<List<string>>(
            Url(famiglia.Mario, "/controparti"), ClientAnagrafiche.Json);

        Assert.Equal(10, suggerite!.Count);
    }
}
