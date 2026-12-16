using System.Net;
using System.Net.Http.Json;
using Casa.Api.Utenze;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;

namespace Casa.Tests.Bollette;

public sealed class UtenzeTests(DatabaseFixture database) : BolletteTestBase(database)
{
    [Fact]
    public async Task Creazione_utenza_luce_propone_kWh()
    {
        var casa = await NuovaCasaAsync();
        var energiaX = await casa.Client.CreaFornitoreAsync("EnergiaX");

        var risposta = await casa.Client.PostAsync(casa.Utenze(), new UtenzaRichiesta(
            "Luce casa", TipoUtenza.Luce, energiaX.Id, "IT001E12345678", ModalitaPagamentoId: casa.Conto));

        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        var utenza = (await risposta.Content.ReadFromJsonAsync<UtenzaDto>(ClientAnagrafiche.Json))!;
        Assert.True(utenza.Id > 0);
        Assert.Equal(UnitaMisura.kWh, utenza.UnitaMisura);
        Assert.Equal(energiaX.Id, utenza.FornitoreId);
        Assert.Equal("EnergiaX", utenza.FornitoreNome);
        Assert.False(utenza.PagamentoAutomatico);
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

    // utenze — Categoria dell'utenza.
    [Fact]
    public async Task Categoria_assegnata_compare_con_id_e_nome_e_senza_resta_nulla()
    {
        var casa = await NuovaCasaAsync();
        var energia = Assert.Single(await casa.Client.CategorieUtenzaAsync());

        var luce = await casa.CreaUtenzaAsync(new UtenzaRichiesta("Luce casa", TipoUtenza.Luce, CategoriaUtenzaId: energia.Id));
        var fibra = await casa.CreaUtenzaAsync(new UtenzaRichiesta("Fibra", TipoUtenza.Internet));

        Assert.Equal((energia.Id, "Spesa energetica"), (luce.CategoriaUtenzaId, luce.CategoriaUtenzaNome));
        Assert.Null(fibra.CategoriaUtenzaId);
        Assert.Null(fibra.CategoriaUtenzaNome);
    }

    [Fact]
    public async Task Categoria_disattivata_resta_accettata_solo_se_gia_assegnata()
    {
        var casa = await NuovaCasaAsync();
        var energia = Assert.Single(await casa.Client.CategorieUtenzaAsync());
        var richiesta = new UtenzaRichiesta("Luce casa", TipoUtenza.Luce, CategoriaUtenzaId: energia.Id);
        var luce = await casa.CreaUtenzaAsync(richiesta);
        await casa.Client.Http.DeleteAsync($"{casa.Client.CategorieUtenza}/{energia.Id}");

        var modifica = await casa.Client.PutAsync($"{casa.Utenze()}/{luce.Id}", richiesta);
        var nuova = await casa.Client.PostAsync(casa.Utenze(), richiesta with { Nome = "Luce box" });

        Assert.Equal(HttpStatusCode.OK, modifica.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, nuova.StatusCode);
        Assert.Contains("\"categoriaUtenzaId\"", await nuova.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Categoria_di_un_altra_abitazione_risponde_400_e_non_salva()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        var categoriaMare = await mare.Client.CreaCategoriaUtenzaAsync("Bagni");

        var risposta = await milano.Client.PostAsync(milano.Utenze(),
            new UtenzaRichiesta("Luce casa", TipoUtenza.Luce, CategoriaUtenzaId: categoriaMare.Id));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        Assert.Contains("\"categoriaUtenzaId\"", await risposta.Content.ReadAsStringAsync());
        Assert.Empty(await milano.Client.Http.GetFromJsonAsync<List<UtenzaDto>>(milano.Utenze(), ClientAnagrafiche.Json) ?? []);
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

    // utenze — Fornitore dall'anagrafica e pagamento automatico.
    private async Task<(CasaDiProva Casa, UtenzaDto Luce, int EnergiaX)> LuceConFornitoreDisattivatoAsync()
    {
        var casa = await NuovaCasaAsync();
        var energiaX = await casa.Client.CreaFornitoreAsync("EnergiaX");
        var luce = await casa.LuceAsync(fornitoreId: energiaX.Id);
        // Usato dall'utenza: l'eliminazione lo disattiva.
        await casa.Client.EliminaFornitoreAsync(energiaX.Id);
        return (casa, luce, energiaX.Id);
    }

    [Fact]
    public async Task Fornitore_disattivato_non_si_indica_su_un_utenza_nuova()
    {
        var (casa, _, energiaX) = await LuceConFornitoreDisattivatoAsync();

        var risposta = await casa.Client.PostAsync(casa.Utenze(), new UtenzaRichiesta("Gas casa", TipoUtenza.Gas, energiaX));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        var problema = await risposta.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ValidationProblemDetails>();
        Assert.Contains("fornitoreId", problema!.Errors.Keys);
    }

    [Fact]
    public async Task Fornitore_disattivato_nuovo_su_un_utenza_esistente_risponde_400()
    {
        var (casa, _, energiaX) = await LuceConFornitoreDisattivatoAsync();
        var gas = await casa.CreaUtenzaAsync(new UtenzaRichiesta("Gas casa", TipoUtenza.Gas));

        var risposta = await casa.Client.PutAsync($"{casa.Utenze()}/{gas.Id}", new UtenzaRichiesta("Gas casa", TipoUtenza.Gas, energiaX));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Fornitore_disattivato_gia_indicato_resta_in_modifica()
    {
        var (casa, luce, energiaX) = await LuceConFornitoreDisattivatoAsync();

        var risposta = await casa.Client.PutAsync($"{casa.Utenze()}/{luce.Id}",
            new UtenzaRichiesta("Luce casa", TipoUtenza.Luce, energiaX, "IT001E99999999"));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var dopo = (await risposta.Content.ReadFromJsonAsync<UtenzaDto>(ClientAnagrafiche.Json))!;
        Assert.Equal(("IT001E99999999", energiaX, "EnergiaX"), (dopo.CodiceFornitura, dopo.FornitoreId, dopo.FornitoreNome));
    }

    [Fact]
    public async Task Fornitore_di_un_altra_abitazione_risponde_400_e_non_salva_nulla()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        var energiaMare = await mare.Client.CreaFornitoreAsync("EnergiaX");

        var risposta = await milano.Client.PostAsync(milano.Utenze(), new UtenzaRichiesta("Luce casa", TipoUtenza.Luce, energiaMare.Id));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        var utenze = await milano.Client.Http.GetFromJsonAsync<List<UtenzaDto>>($"{milano.Utenze()}?includiInattive=true", ClientAnagrafiche.Json);
        Assert.Empty(utenze!);
    }

    [Fact]
    public async Task Attivazione_del_pagamento_automatico()
    {
        var casa = await NuovaCasaAsync();
        var fibra = await casa.CreaUtenzaAsync(new UtenzaRichiesta("Fibra casa", TipoUtenza.Internet));

        var risposta = await casa.Client.PutAsync($"{casa.Utenze()}/{fibra.Id}",
            new UtenzaRichiesta("Fibra casa", TipoUtenza.Internet, PagamentoAutomatico: true));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.True((await risposta.Content.ReadFromJsonAsync<UtenzaDto>(ClientAnagrafiche.Json))!.PagamentoAutomatico);
        var elenco = await casa.Client.Http.GetFromJsonAsync<List<UtenzaDto>>(casa.Utenze(), ClientAnagrafiche.Json);
        Assert.True(Assert.Single(elenco!).PagamentoAutomatico);
    }

    [Fact]
    public async Task Utenza_senza_indicazione_non_ha_il_pagamento_automatico()
    {
        var casa = await NuovaCasaAsync();

        var fibra = await casa.CreaUtenzaAsync(new UtenzaRichiesta("Fibra casa", TipoUtenza.Internet));

        Assert.False(fibra.PagamentoAutomatico);
    }
}
