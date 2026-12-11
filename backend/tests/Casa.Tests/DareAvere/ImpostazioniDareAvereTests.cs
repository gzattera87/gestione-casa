using System.Net;
using System.Net.Http.Json;
using Casa.Api.DareAvere;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.DareAvere;

// dare-avere — Impostazioni categorie; categorie — Disattivazione invece di cancellazione.
public sealed class ImpostazioniDareAvereTests(DatabaseFixture database) : DareAvereTestBase(database)
{
    private static async Task<ImpostazioniDareAvereDto> ImpostazioniAsync(CasaDiProva casa) =>
        (await casa.Client.Http.GetFromJsonAsync<ImpostazioniDareAvereDto>(Url(casa, "/impostazioni"), ClientAnagrafiche.Json))!;

    [Fact]
    public async Task L_amministratore_configura_e_ogni_membro_legge()
    {
        var famiglia = await NuovaFamigliaAsync();
        Assert.Null((await ImpostazioniAsync(famiglia.Anna)).CategoriaDebitiId);

        var (prestiti, rimborsi) = await ConfiguraAsync(famiglia.Mario);

        var lette = await ImpostazioniAsync(famiglia.Anna);
        Assert.Equal(new ImpostazioniDareAvereDto(prestiti, "Prestiti", true, rimborsi, "Rimborsi ricevuti", true), lette);

        (await ImpostaCategorieAsync(famiglia.Mario, null, null)).EnsureSuccessStatusCode();
        Assert.Null((await ImpostazioniAsync(famiglia.Mario)).CategoriaCreditiId);
    }

    [Fact]
    public async Task Tipo_sbagliato_e_categoria_di_un_altra_abitazione_sono_rifiutati_sul_campo()
    {
        var famiglia = await NuovaFamigliaAsync();
        var mario = famiglia.Mario;
        var altra = await NuovaCasaAsync("Altro");

        await ErroreSulCampoAsync(await ImpostaCategorieAsync(mario, mario.Categoria("Stipendio"), null), "categoriaDebitiId");
        await ErroreSulCampoAsync(
            await ImpostaCategorieAsync(mario, null, mario.Categoria("Spesa alimentare")), "categoriaCreditiId");
        await ErroreSulCampoAsync(
            await ImpostaCategorieAsync(mario, null, altra.Categoria("Stipendio")), "categoriaCreditiId");
    }

    [Fact]
    public async Task Un_membro_non_puo_modificare()
    {
        var famiglia = await NuovaFamigliaAsync();

        var risposta = await ImpostaCategorieAsync(famiglia.Anna, famiglia.Anna.Categoria("Spesa alimentare"), null);

        Assert.Equal(HttpStatusCode.Forbidden, risposta.StatusCode);
    }

    [Fact]
    public async Task Una_categoria_configurata_senza_movimenti_si_disattiva_e_resta_accettata_se_invariata()
    {
        var famiglia = await NuovaFamigliaAsync();
        var mario = famiglia.Mario;
        var (prestiti, rimborsi) = await ConfiguraAsync(mario);

        await EliminaCategoriaAsync(mario, prestiti);

        var categoria = (await mario.Client.CategorieAsync("?includiInattive=true")).Single(c => c.Id == prestiti);
        Assert.False(categoria.Attiva);
        Assert.False((await ImpostazioniAsync(mario)).CategoriaDebitiAttiva);
        Assert.Equal(HttpStatusCode.OK, (await ImpostaCategorieAsync(mario, prestiti, rimborsi)).StatusCode);

        // Tolta dalle impostazioni, disattivata com'è non si può più scegliere.
        (await ImpostaCategorieAsync(mario, null, rimborsi)).EnsureSuccessStatusCode();
        await ErroreSulCampoAsync(await ImpostaCategorieAsync(mario, prestiti, rimborsi), "categoriaDebitiId");
    }

    [Fact]
    public async Task L_abitazione_con_impostazioni_e_voci_saldate_si_cancella()
    {
        var famiglia = await NuovaFamigliaAsync();
        var mario = famiglia.Mario;
        await ConfiguraAsync(mario);
        var debito = await CreaVoceAsync(mario, TipoVoceDareAvere.Debito, "Paolo", 50m);
        var credito = await CreaVoceAsync(mario, TipoVoceDareAvere.Credito, "Luca", 35m);
        (await SaldaAsync(mario, debito.Id, mario.Contanti)).EnsureSuccessStatusCode();
        (await SaldaAsync(mario, credito.Id, mario.Contanti)).EnsureSuccessStatusCode();
        var id = mario.Client.AbitazioneId;

        var eliminate = await ConDbAsync(db => db.Abitazioni.Where(a => a.Id == id).ExecuteDeleteAsync());

        Assert.Equal(1, eliminate);
        Assert.Equal(0, await ConDbAsync(db => db.VociDareAvere.IgnoreQueryFilters().CountAsync(v => v.AbitazioneId == id)));
        Assert.Equal(0, await NumeroMovimentiAsync(mario));
    }
}
