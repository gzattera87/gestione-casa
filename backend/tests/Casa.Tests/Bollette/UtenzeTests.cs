using System.Net;
using System.Net.Http.Json;
using Casa.Api.Utenze;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;

namespace Casa.Tests.Bollette;

public sealed class UtenzeTests(DatabaseFixture database) : BolletteTestBase(database)
{
    [Fact]
    public async Task Creazione_utenza_luce_propone_kWh()
    {
        var casa = await NuovaCasaAsync();

        var risposta = await casa.Client.PostAsync(casa.Utenze(), new UtenzaRichiesta(
            "Luce casa", TipoUtenza.Luce, " EnergiaX ", "IT001E12345678", ModalitaPagamentoId: casa.Conto));

        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        var utenza = (await risposta.Content.ReadFromJsonAsync<UtenzaDto>(ClientAnagrafiche.Json))!;
        Assert.True(utenza.Id > 0);
        Assert.Equal(UnitaMisura.kWh, utenza.UnitaMisura);
        Assert.Equal("EnergiaX", utenza.Fornitore);
        Assert.Equal("IT001E12345678", utenza.CodiceFornitura);
        Assert.Equal("Conto corrente", utenza.ModalitaPagamentoNome);
        Assert.True(utenza.Attiva);
    }

    [Theory]
    [InlineData(TipoUtenza.Gas, UnitaMisura.Smc)]
    [InlineData(TipoUtenza.Acqua, UnitaMisura.MetriCubi)]
    [InlineData(TipoUtenza.Internet, UnitaMisura.Nessuna)]
    public async Task Unita_di_misura_predefinita_per_tipo(TipoUtenza tipo, UnitaMisura attesa)
    {
        var casa = await NuovaCasaAsync();

        var utenza = await casa.CreaUtenzaAsync(new UtenzaRichiesta($"Utenza {tipo}", tipo));

        Assert.Equal(attesa, utenza.UnitaMisura);
    }

    [Fact]
    public async Task Unita_indicata_esplicitamente_vince_su_quella_proposta()
    {
        var casa = await NuovaCasaAsync();

        var utenza = await casa.CreaUtenzaAsync(new UtenzaRichiesta("Acqua pozzo", TipoUtenza.Acqua, UnitaMisura: UnitaMisura.Litri));

        Assert.Equal(UnitaMisura.Litri, utenza.UnitaMisura);
    }

    [Fact]
    public async Task Nome_duplicato_anche_con_maiuscole_diverse_risponde_409()
    {
        var casa = await NuovaCasaAsync();
        await casa.LuceAsync();

        var risposta = await casa.Client.PostAsync(casa.Utenze(), new UtenzaRichiesta("LUCE CASA", TipoUtenza.Luce));

        Assert.Equal(HttpStatusCode.Conflict, risposta.StatusCode);
    }

    [Fact]
    public async Task Utenza_senza_bollette_si_elimina_con_bollette_si_disattiva()
    {
        var casa = await NuovaCasaAsync();
        var vecchia = await casa.LuceAsync();
        var mai = await casa.CreaUtenzaAsync(new UtenzaRichiesta("Gas", TipoUtenza.Gas));
        var bolletta = await casa.CreaBollettaAsync(BollettaLuce(vecchia.Id));

        Assert.Equal(HttpStatusCode.NoContent, (await casa.Client.Http.DeleteAsync($"{casa.Utenze()}/{vecchia.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await casa.Client.Http.DeleteAsync($"{casa.Utenze()}/{mai.Id}")).StatusCode);
        var nuova = await casa.LuceAsync("Luce casa – nuovo fornitore");

        var attive = (await casa.Client.Http.GetFromJsonAsync<List<UtenzaDto>>(casa.Utenze(), ClientAnagrafiche.Json))!;
        var tutte = (await casa.Client.Http.GetFromJsonAsync<List<UtenzaDto>>($"{casa.Utenze()}?includiInattive=true", ClientAnagrafiche.Json))!;
        Assert.Equal([nuova.Id], attive.Select(u => u.Id));
        Assert.Contains(tutte, u => u.Id == vecchia.Id && !u.Attiva);
        Assert.DoesNotContain(tutte, u => u.Id == mai.Id);

        // Le bollette della vecchia utenza restano consultabili, ma non se ne registrano di nuove.
        Assert.Equal("Luce casa", (await casa.BollettaAsync(bolletta.Id)).UtenzaNome);
        var nuovaBolletta = await casa.Client.PostAsync(casa.Bollette(), BollettaLuce(vecchia.Id));
        Assert.Equal(HttpStatusCode.BadRequest, nuovaBolletta.StatusCode);
    }

    [Fact]
    public async Task Modalita_abituale_usata_da_un_utenza_si_disattiva_invece_di_eliminarsi()
    {
        var casa = await NuovaCasaAsync();
        await casa.CreaUtenzaAsync(new UtenzaRichiesta("Luce", TipoUtenza.Luce, ModalitaPagamentoId: casa.Contanti));

        var risposta = await casa.Client.Http.DeleteAsync($"{casa.Client.Modalita}/{casa.Contanti}");

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.Contains(await casa.Client.ModalitaAsync("?includiInattive=true"), m => m.Id == casa.Contanti && !m.Attiva);
    }

    [Fact]
    public async Task Utenza_di_un_altra_abitazione_risponde_404()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        var luceMare = await mare.LuceAsync();
        var url = $"{milano.Utenze()}/{luceMare.Id}";

        Assert.Equal(HttpStatusCode.NotFound, (await milano.Client.Http.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await milano.Client.PutAsync(url, new UtenzaRichiesta("X", TipoUtenza.Luce))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await milano.Client.Http.DeleteAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Modalita_abituale_di_un_altra_abitazione_risponde_400()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");

        var risposta = await milano.Client.PostAsync(milano.Utenze(), new UtenzaRichiesta("Luce", TipoUtenza.Luce, ModalitaPagamentoId: mare.Conto));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }
}
