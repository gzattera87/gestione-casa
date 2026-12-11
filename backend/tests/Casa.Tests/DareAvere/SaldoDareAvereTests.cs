using System.Net;
using System.Net.Http.Json;
using Casa.Api.Abitazioni;
using Casa.Api.DareAvere;
using Casa.Api.Movimenti;
using Casa.Api.Ripartizione;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;

namespace Casa.Tests.DareAvere;

// dare-avere — Saldo, categoria non configurata, ripartizione, annullamento, movimento collegato.
public sealed class SaldoDareAvereTests(DatabaseFixture database) : DareAvereTestBase(database)
{
    private static async Task<(VoceDareAvereDto Voce, MovimentoDto Movimento)> SaldataAsync(
        CasaDiProva casa, TipoVoceDareAvere tipo, string controparte, decimal importo, int modalita, string? descrizione = null)
    {
        var voce = await CreaVoceAsync(casa, tipo, controparte, importo, descrizione: descrizione);
        var risposta = await SaldaAsync(casa, voce.Id, modalita);
        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var saldata = await LeggiAsync<VoceDareAvereDto>(risposta);
        var movimento = await casa.Client.Http.GetFromJsonAsync<MovimentoDto>(
            $"{casa.Movimenti}/{saldata.MovimentoId}", ClientAnagrafiche.Json);
        return (saldata, movimento!);
    }

    [Fact]
    public async Task Saldare_un_debito_crea_l_uscita_nella_categoria_dei_debiti()
    {
        var famiglia = await NuovaFamigliaAsync();
        var mario = famiglia.Mario;
        var (prestiti, _) = await ConfiguraAsync(mario);

        var (voce, movimento) = await SaldataAsync(mario, TipoVoceDareAvere.Debito, "Paolo", 50m, mario.Contanti);

        Assert.True(voce.Saldata);
        Assert.Equal(Febbraio10, voce.DataSaldo);
        Assert.Equal(mario.Contanti, voce.ModalitaSaldoId);
        Assert.Equal(TipoMovimento.Uscita, movimento.Tipo);
        Assert.Equal(50m, movimento.Importo);
        Assert.Equal(Febbraio10, movimento.Data);
        Assert.Equal(prestiti, movimento.CategoriaId);
        Assert.Equal(mario.Contanti, movimento.ModalitaPagamentoId);
        Assert.Equal("Debito verso Paolo", movimento.Descrizione);
        Assert.Equal(mario.Client.UtenteId, movimento.CreatoDaUtenteId);
        Assert.Null(movimento.FornitoreId);
        Assert.True(movimento.DaDareAvere);
    }

    [Fact]
    public async Task Saldare_un_credito_crea_l_entrata_nella_categoria_dei_crediti()
    {
        var famiglia = await NuovaFamigliaAsync();
        var mario = famiglia.Mario;
        var (_, rimborsi) = await ConfiguraAsync(mario);

        var (_, movimento) = await SaldataAsync(
            mario, TipoVoceDareAvere.Credito, "Luca", 35m, mario.Contanti, "Cena pizzeria");

        Assert.Equal(TipoMovimento.Entrata, movimento.Tipo);
        Assert.Equal(rimborsi, movimento.CategoriaId);
        Assert.Equal("Credito da Luca – Cena pizzeria", movimento.Descrizione);
    }

    [Fact]
    public async Task Una_voce_gia_saldata_non_si_salda_di_nuovo()
    {
        var famiglia = await NuovaFamigliaAsync();
        var mario = famiglia.Mario;
        await ConfiguraAsync(mario);
        var (voce, _) = await SaldataAsync(mario, TipoVoceDareAvere.Debito, "Paolo", 50m, mario.Contanti);

        var risposta = await SaldaAsync(mario, voce.Id, mario.Contanti);

        Assert.Equal(HttpStatusCode.Conflict, risposta.StatusCode);
        Assert.Equal(1, await NumeroMovimentiAsync(mario));
    }

    [Fact]
    public async Task Senza_categoria_configurata_o_con_categoria_disattivata_il_saldo_e_rifiutato()
    {
        var famiglia = await NuovaFamigliaAsync();
        var mario = famiglia.Mario;
        var credito = await CreaVoceAsync(mario, TipoVoceDareAvere.Credito, "Luca", 35m);
        var debito = await CreaVoceAsync(mario, TipoVoceDareAvere.Debito, "Paolo", 50m);

        var nonConfigurata = await SaldaAsync(mario, credito.Id, mario.Contanti);
        var (prestiti, _) = await ConfiguraAsync(mario);
        await EliminaCategoriaAsync(mario, prestiti);
        var disattivata = await SaldaAsync(mario, debito.Id, mario.Contanti);

        Assert.Equal(HttpStatusCode.Conflict, nonConfigurata.StatusCode);
        Assert.Contains("impostazioni dare/avere", await nonConfigurata.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Conflict, disattivata.StatusCode);
        Assert.Equal(2, (await ElencoAsync(mario)).Voci.Count);
        Assert.Equal(0, await NumeroMovimentiAsync(mario));
    }

    [Fact]
    public async Task Modalita_disattivata_di_altra_abitazione_o_di_altri_per_un_credito_sono_rifiutate()
    {
        var famiglia = await NuovaFamigliaAsync();
        var mario = famiglia.Mario;
        await ConfiguraAsync(mario);
        var altra = await NuovaCasaAsync("Altro");
        var debito = await CreaVoceAsync(mario, TipoVoceDareAvere.Debito, "Paolo", 50m);
        var creditoAnna = await CreaVoceAsync(famiglia.Anna, TipoVoceDareAvere.Credito, "Sara", 20m);
        // Un movimento su "Contanti" fa sì che l'eliminazione la disattivi.
        await mario.UscitaAsync(1m, Febbraio5, modalita: mario.Contanti);
        (await mario.Client.Http.DeleteAsync($"{mario.Client.Modalita}/{mario.Contanti}")).EnsureSuccessStatusCode();

        await ErroreSulCampoAsync(await SaldaAsync(mario, debito.Id, mario.Contanti), "modalitaPagamentoId");
        await ErroreSulCampoAsync(await SaldaAsync(mario, debito.Id, altra.Contanti), "modalitaPagamentoId");
        await ErroreSulCampoAsync(
            await SaldaAsync(famiglia.Anna, creditoAnna.Id, famiglia.BonificoMario), "modalitaPagamentoId");

        Assert.Single((await ElencoAsync(mario)).Voci);
        Assert.Single((await ElencoAsync(famiglia.Anna)).Voci);
        Assert.Equal(1, await NumeroMovimentiAsync(mario));
    }

    [Fact]
    public async Task Una_voce_di_un_altra_abitazione_non_si_salda()
    {
        var famiglia = await NuovaFamigliaAsync();
        var mario = famiglia.Mario;
        await ConfiguraAsync(mario);
        var creata = await mario.Client.PostAsync("/api/v1/abitazioni", new AbitazioneRichiesta("Casa al mare"));
        creata.EnsureSuccessStatusCode();
        var me = (await mario.Client.Http.GetFromJsonAsync<MeTests.MeRisposta>("/api/v1/me"))!;
        var alMare = await CaricaAsync(await ClientAnagrafiche.PerAbitazioneAsync(
            mario.Client.Http, me.Abitazioni.Single(a => a.Id != mario.Client.AbitazioneId).Id));
        var voce = await CreaVoceAsync(alMare, TipoVoceDareAvere.Debito, "Paolo", 50m);

        var risposta = await SaldaAsync(mario, voce.Id, mario.Contanti);

        Assert.Equal(HttpStatusCode.NotFound, risposta.StatusCode);
        Assert.Equal(0, await NumeroMovimentiAsync(mario));
        Assert.Equal(0, await NumeroMovimentiAsync(alMare));
    }

    [Fact]
    public async Task Con_la_ripartizione_attiva_il_debito_saldato_resta_a_carico_del_proprietario()
    {
        var famiglia = await NuovaFamigliaAsync();
        var mario = famiglia.Mario;
        await ConfiguraAsync(mario);
        var ripartizione = $"/api/v1/abitazioni/{mario.Client.AbitazioneId}/ripartizione";
        (await mario.Client.PutAsync(ripartizione, new ImpostazioniRipartizioneRichiesta(true, new DateOnly(2027, 1, 1))))
            .EnsureSuccessStatusCode();

        var (_, movimento) = await SaldataAsync(mario, TipoVoceDareAvere.Debito, "Paolo", 50m, mario.Conto);

        Assert.Equal(mario.Client.UtenteId, movimento.PagatoDaUtenteId);
        Assert.Equal(DivisioneSpesa.Personale, movimento.Divisione);
        var saldi = (await mario.Client.Http.GetFromJsonAsync<SaldiRipartizioneDto>(
            $"{ripartizione}/saldi", ClientAnagrafiche.Json))!;
        Assert.All(saldi.Membri, m => Assert.Equal(0m, m.Saldo));
    }

    [Fact]
    public async Task Annullare_il_saldo_elimina_il_movimento_e_riapre_la_voce()
    {
        var famiglia = await NuovaFamigliaAsync();
        var mario = famiglia.Mario;
        await ConfiguraAsync(mario);
        var (voce, _) = await SaldataAsync(mario, TipoVoceDareAvere.Debito, "Paolo", 50m, mario.Contanti);

        var annullato = await mario.Client.Http.DeleteAsync(Url(mario, $"/{voce.Id}/saldo"));
        var ripetuto = await mario.Client.Http.DeleteAsync(Url(mario, $"/{voce.Id}/saldo"));

        Assert.Equal(HttpStatusCode.OK, annullato.StatusCode);
        Assert.False((await LeggiAsync<VoceDareAvereDto>(annullato)).Saldata);
        Assert.Equal(HttpStatusCode.Conflict, ripetuto.StatusCode);
        Assert.Equal(0, await NumeroMovimentiAsync(mario));
        Assert.Equal(voce.Id, Assert.Single((await ElencoAsync(mario)).Voci).Id);
    }

    [Fact]
    public async Task Il_movimento_di_saldo_non_si_modifica_ne_si_elimina_dai_movimenti()
    {
        var famiglia = await NuovaFamigliaAsync();
        var mario = famiglia.Mario;
        var (prestiti, _) = await ConfiguraAsync(mario);
        var (_, movimento) = await SaldataAsync(mario, TipoVoceDareAvere.Debito, "Paolo", 50m, mario.Contanti);
        var url = $"{famiglia.Anna.Movimenti}/{movimento.Id}";

        var modifica = await famiglia.Anna.Client.PutAsync(
            url, new MovimentoRichiesta(TipoMovimento.Uscita, Febbraio10, 1m, prestiti, mario.Contanti));
        var eliminazione = await famiglia.Anna.Client.Http.DeleteAsync(url);

        Assert.Equal(HttpStatusCode.Conflict, modifica.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, eliminazione.StatusCode);
        Assert.Contains("sezione Dare/Avere", await eliminazione.Content.ReadAsStringAsync());
        var elenco = await famiglia.Anna.MeseAsync(2027, 2);
        Assert.True(Assert.Single(elenco.Movimenti).DaDareAvere);
    }

    [Fact]
    public async Task L_entrata_di_saldo_di_un_altro_membro_resta_un_404()
    {
        var famiglia = await NuovaFamigliaAsync();
        var mario = famiglia.Mario;
        await ConfiguraAsync(mario);
        var (_, movimento) = await SaldataAsync(mario, TipoVoceDareAvere.Credito, "Luca", 35m, famiglia.BonificoMario);

        var risposta = await famiglia.Anna.Client.Http.DeleteAsync($"{famiglia.Anna.Movimenti}/{movimento.Id}");

        Assert.Equal(HttpStatusCode.NotFound, risposta.StatusCode);
    }
}
