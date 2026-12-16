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
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.DareAvere;

// dare-avere — Saldo raggruppato, indicazione del gruppo, annullamento ed eliminazione nei gruppi.
public sealed class SaldoGruppoDareAvereTests(DatabaseFixture database) : DareAvereTestBase(database)
{
    private static Task<HttpResponseMessage> SaldaGruppoAsync(CasaDiProva casa, int modalitaId, params int[] ids) =>
        casa.Client.PostAsync(Url(casa, "/saldi"), new SaldoGruppoRichiesta([.. ids], Febbraio10, modalitaId));

    private static async Task<SaldoGruppoDto> GruppoSaldatoAsync(CasaDiProva casa, int modalitaId, params int[] ids)
    {
        var risposta = await SaldaGruppoAsync(casa, modalitaId, ids);
        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        return await LeggiAsync<SaldoGruppoDto>(risposta);
    }

    private static async Task<MovimentoDto> MovimentoAsync(CasaDiProva casa, int id) =>
        (await casa.Client.Http.GetFromJsonAsync<MovimentoDto>($"{casa.Movimenti}/{id}", ClientAnagrafiche.Json))!;

    private static Task<HttpResponseMessage> AnnullaAsync(CasaDiProva casa, int id, string? ambito = null) =>
        casa.Client.Http.DeleteAsync(Url(casa, $"/{id}/saldo{(ambito is null ? "" : $"?ambito={ambito}")}"));

    private static Task<HttpResponseMessage> EliminaAsync(CasaDiProva casa, int id) =>
        casa.Client.Http.DeleteAsync(Url(casa, $"/{id}"));

    /// <summary>Tre debiti verso Paolo di 50, 20 e 12,50 €, in ordine di data.</summary>
    private static async Task<int[]> TreDebitiAsync(CasaDiProva casa) =>
    [
        (await CreaVoceAsync(casa, TipoVoceDareAvere.Debito, "Paolo", 50m, new DateOnly(2027, 2, 1), "Cena")).Id,
        (await CreaVoceAsync(casa, TipoVoceDareAvere.Debito, "paolo", 20m, new DateOnly(2027, 2, 2), "Taxi")).Id,
        (await CreaVoceAsync(casa, TipoVoceDareAvere.Debito, "Paolo", 12.50m, new DateOnly(2027, 2, 3), "Regalo")).Id,
    ];

    /// <summary>Nessuna voce saldata e nessun movimento.</summary>
    private async Task NienteSaldatoAsync(CasaDiProva casa, int voci)
    {
        var elenco = await ElencoAsync(casa, "?stato=aperte");
        Assert.Equal(voci, elenco.Voci.Count);
        Assert.Equal(0, await NumeroMovimentiAsync(casa));
    }

    [Fact]
    public async Task Piu_debiti_generano_una_sola_uscita()
    {
        var mario = (await NuovaFamigliaAsync()).Mario;
        var (prestiti, _) = await ConfiguraAsync(mario);
        var ids = await TreDebitiAsync(mario);

        var saldo = await GruppoSaldatoAsync(mario, mario.Contanti, ids);

        Assert.Equal(3, saldo.Voci.Count);
        Assert.All(saldo.Voci, v =>
        {
            Assert.True(v.Saldata);
            Assert.Equal(Febbraio10, v.DataSaldo);
            Assert.Equal(mario.Contanti, v.ModalitaSaldoId);
            Assert.Equal(3, v.VociNelSaldo);
            Assert.Equal(82.50m, v.ImportoSaldo);
        });
        var movimento = await MovimentoAsync(mario, Assert.Single(saldo.Voci.Select(v => v.MovimentoId).Distinct())!.Value);
        Assert.Equal(TipoMovimento.Uscita, movimento.Tipo);
        Assert.Equal(82.50m, movimento.Importo);
        Assert.Equal(prestiti, movimento.CategoriaId);
        Assert.Equal("Debito verso Paolo – Cena, Taxi, Regalo", movimento.Descrizione);
        Assert.Equal(1, await NumeroMovimentiAsync(mario));
    }

    [Fact]
    public async Task Piu_crediti_generano_una_sola_entrata()
    {
        var mario = (await NuovaFamigliaAsync()).Mario;
        var (_, rimborsi) = await ConfiguraAsync(mario);
        var primo = await CreaVoceAsync(mario, TipoVoceDareAvere.Credito, "Luca", 35m);
        var secondo = await CreaVoceAsync(mario, TipoVoceDareAvere.Credito, "Luca", 15m);

        var saldo = await GruppoSaldatoAsync(mario, mario.Contanti, primo.Id, secondo.Id);

        var movimento = await MovimentoAsync(mario, saldo.Voci[0].MovimentoId!.Value);
        Assert.Equal(TipoMovimento.Entrata, movimento.Tipo);
        Assert.Equal(50m, movimento.Importo);
        Assert.Equal(rimborsi, movimento.CategoriaId);
    }

    [Fact]
    public async Task Voce_gia_saldata_e_categoria_mancante_danno_409()
    {
        var mario = (await NuovaFamigliaAsync()).Mario;
        var aperto = await CreaVoceAsync(mario, TipoVoceDareAvere.Credito, "Luca", 35m);
        var altro = await CreaVoceAsync(mario, TipoVoceDareAvere.Credito, "Luca", 15m);

        var senzaCategoria = await SaldaGruppoAsync(mario, mario.Contanti, aperto.Id, altro.Id);

        Assert.Equal(HttpStatusCode.Conflict, senzaCategoria.StatusCode);
        await NienteSaldatoAsync(mario, 2);

        await ConfiguraAsync(mario);
        (await SaldaAsync(mario, altro.Id, mario.Contanti)).EnsureSuccessStatusCode();
        var giaSaldata = await SaldaGruppoAsync(mario, mario.Contanti, aperto.Id, altro.Id);

        Assert.Equal(HttpStatusCode.Conflict, giaSaldata.StatusCode);
        Assert.Equal(aperto.Id, Assert.Single((await ElencoAsync(mario)).Voci).Id);
        Assert.Equal(1, await NumeroMovimentiAsync(mario));
    }

    [Fact]
    public async Task Voci_non_omogenee_elenco_non_valido_e_somma_eccessiva_danno_400()
    {
        var mario = (await NuovaFamigliaAsync()).Mario;
        await ConfiguraAsync(mario);
        var paolo = await CreaVoceAsync(mario, TipoVoceDareAvere.Debito, "Paolo", 50m);
        var credito = await CreaVoceAsync(mario, TipoVoceDareAvere.Credito, "Paolo", 50m);
        var sara = await CreaVoceAsync(mario, TipoVoceDareAvere.Debito, "Sara", 50m);
        var enorme1 = await CreaVoceAsync(mario, TipoVoceDareAvere.Debito, "Ugo", 9_999_999_999.99m);
        var enorme2 = await CreaVoceAsync(mario, TipoVoceDareAvere.Debito, "Ugo", 0.01m);

        int[][] elenchi =
        [
            [paolo.Id, credito.Id],
            [paolo.Id, sara.Id],
            [],
            [.. Enumerable.Range(1, 101)],
            [paolo.Id, paolo.Id],
            [enorme1.Id, enorme2.Id],
        ];
        foreach (var ids in elenchi)
        {
            await ErroreSulCampoAsync(await SaldaGruppoAsync(mario, mario.Contanti, ids), "vociIds");
        }

        await NienteSaldatoAsync(mario, 5);
    }

    [Fact]
    public async Task Modalita_disattivata_o_di_altra_abitazione_da_400()
    {
        var mario = (await NuovaFamigliaAsync()).Mario;
        await ConfiguraAsync(mario);
        var altra = await NuovaCasaAsync("Altro");
        var ids = await TreDebitiAsync(mario);
        // Un movimento su "Contanti" fa sì che l'eliminazione la disattivi.
        await mario.UscitaAsync(1m, Febbraio5, modalita: mario.Contanti);
        (await mario.Client.Http.DeleteAsync($"{mario.Client.Modalita}/{mario.Contanti}")).EnsureSuccessStatusCode();

        await ErroreSulCampoAsync(await SaldaGruppoAsync(mario, mario.Contanti, ids), "modalitaPagamentoId");
        await ErroreSulCampoAsync(await SaldaGruppoAsync(mario, altra.Contanti, ids), "modalitaPagamentoId");

        Assert.Equal(3, (await ElencoAsync(mario)).Voci.Count);
        Assert.Equal(1, await NumeroMovimentiAsync(mario));
    }

    [Fact]
    public async Task Voci_di_altri_di_altre_abitazioni_e_non_membri_danno_404()
    {
        var famiglia = await NuovaFamigliaAsync();
        var mario = famiglia.Mario;
        await ConfiguraAsync(mario);
        var mia = await CreaVoceAsync(mario, TipoVoceDareAvere.Debito, "Paolo", 50m);
        var diAnna = await CreaVoceAsync(famiglia.Anna, TipoVoceDareAvere.Debito, "Paolo", 20m);
        var creata = await mario.Client.PostAsync("/api/v1/abitazioni", new AbitazioneRichiesta("Casa al mare"));
        creata.EnsureSuccessStatusCode();
        var me = (await mario.Client.Http.GetFromJsonAsync<MeTests.MeRisposta>("/api/v1/me"))!;
        var alMare = await CaricaAsync(await ClientAnagrafiche.PerAbitazioneAsync(
            mario.Client.Http, me.Abitazioni.Single(a => a.Id != mario.Client.AbitazioneId).Id));
        var diMare = await CreaVoceAsync(alMare, TipoVoceDareAvere.Debito, "Paolo", 10m);
        var estraneo = await NuovaCasaAsync("Estraneo");

        var altroMembro = await SaldaGruppoAsync(famiglia.Anna, famiglia.BonificoMario, diAnna.Id, mia.Id);
        var altraCasa = await SaldaGruppoAsync(mario, mario.Contanti, mia.Id, diMare.Id);
        var nonMembro = await estraneo.Client.PostAsync(
            Url(mario, "/saldi"), new SaldoGruppoRichiesta([mia.Id], Febbraio10, mario.Contanti));

        Assert.Equal(HttpStatusCode.NotFound, altroMembro.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, altraCasa.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, nonMembro.StatusCode);
        await NienteSaldatoAsync(mario, 1);
        Assert.Single((await ElencoAsync(famiglia.Anna)).Voci);
        Assert.Equal(0, await NumeroMovimentiAsync(alMare));
    }

    [Fact]
    public async Task Due_saldi_contemporanei_con_una_voce_in_comune_creano_un_solo_movimento()
    {
        var mario = (await NuovaFamigliaAsync()).Mario;
        await ConfiguraAsync(mario);
        var ids = await TreDebitiAsync(mario);

        var risposte = await Task.WhenAll(
            SaldaGruppoAsync(mario, mario.Contanti, ids[0], ids[1]),
            SaldaGruppoAsync(mario, mario.Contanti, ids[1], ids[2]));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Conflict], risposte.Select(r => r.StatusCode).Order());
        Assert.Equal(1, await NumeroMovimentiAsync(mario));
    }

    [Fact]
    public async Task L_elenco_indica_quante_voci_ha_il_saldo()
    {
        var mario = (await NuovaFamigliaAsync()).Mario;
        await ConfiguraAsync(mario);
        var ids = await TreDebitiAsync(mario);
        var sola = await CreaVoceAsync(mario, TipoVoceDareAvere.Debito, "Sara", 5m);
        var aperta = await CreaVoceAsync(mario, TipoVoceDareAvere.Debito, "Sara", 7m);
        await GruppoSaldatoAsync(mario, mario.Contanti, ids);
        (await SaldaAsync(mario, sola.Id, mario.Contanti)).EnsureSuccessStatusCode();

        var voci = (await ElencoAsync(mario, "?stato=tutte")).Voci.ToDictionary(v => v.Id);

        Assert.Equal((0, null), (voci[aperta.Id].VociNelSaldo, voci[aperta.Id].ImportoSaldo));
        Assert.Equal((1, (decimal?)5m), (voci[sola.Id].VociNelSaldo, voci[sola.Id].ImportoSaldo));
        Assert.Equal((3, (decimal?)82.50m), (voci[ids[0]].VociNelSaldo, voci[ids[0]].ImportoSaldo));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("gruppo")]
    public async Task Annullare_il_gruppo_riapre_tutte_le_voci(string? ambito)
    {
        var mario = (await NuovaFamigliaAsync()).Mario;
        await ConfiguraAsync(mario);
        var ids = await TreDebitiAsync(mario);
        await GruppoSaldatoAsync(mario, mario.Contanti, ids);

        var risposta = await AnnullaAsync(mario, ids[1], ambito);

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.False((await LeggiAsync<VoceDareAvereDto>(risposta)).Saldata);
        await NienteSaldatoAsync(mario, 3);
    }

    [Fact]
    public async Task Annullare_una_voce_alla_volta_riduce_il_movimento_fino_a_eliminarlo()
    {
        var mario = (await NuovaFamigliaAsync()).Mario;
        await ConfiguraAsync(mario);
        var ids = await TreDebitiAsync(mario);
        var movimentoId = (await GruppoSaldatoAsync(mario, mario.Contanti, ids)).Voci[0].MovimentoId!.Value;

        (await AnnullaAsync(mario, ids[1], "voce")).EnsureSuccessStatusCode();

        var movimento = await MovimentoAsync(mario, movimentoId);
        Assert.Equal(62.50m, movimento.Importo);
        Assert.Equal("Debito verso Paolo – Cena, Regalo", movimento.Descrizione);
        Assert.Equal(Febbraio10, movimento.Data);
        Assert.Equal(mario.Contanti, movimento.ModalitaPagamentoId);
        Assert.Equal(2, (await ElencoAsync(mario, "?stato=saldate")).Voci.Count);

        (await AnnullaAsync(mario, ids[0], "voce")).EnsureSuccessStatusCode();
        (await AnnullaAsync(mario, ids[2], "voce")).EnsureSuccessStatusCode();

        await NienteSaldatoAsync(mario, 3);
    }

    [Fact]
    public async Task Ambito_non_valido_da_400_e_voce_aperta_409()
    {
        var mario = (await NuovaFamigliaAsync()).Mario;
        await ConfiguraAsync(mario);
        var voce = await CreaVoceAsync(mario, TipoVoceDareAvere.Debito, "Paolo", 50m);

        await ErroreSulCampoAsync(await AnnullaAsync(mario, voce.Id, "tutto"), "ambito");
        var aperta = await AnnullaAsync(mario, voce.Id, "voce");

        Assert.Equal(HttpStatusCode.Conflict, aperta.StatusCode);
    }

    [Fact]
    public async Task Eliminare_una_voce_del_gruppo_riduce_il_movimento_e_l_ultima_lo_elimina()
    {
        var mario = (await NuovaFamigliaAsync()).Mario;
        await ConfiguraAsync(mario);
        var ids = await TreDebitiAsync(mario);
        var movimentoId = (await GruppoSaldatoAsync(mario, mario.Contanti, ids)).Voci[0].MovimentoId!.Value;

        Assert.Equal(HttpStatusCode.NoContent, (await EliminaAsync(mario, ids[1])).StatusCode);

        Assert.Equal(62.50m, (await MovimentoAsync(mario, movimentoId)).Importo);
        Assert.Equal(2, (await ElencoAsync(mario, "?stato=saldate")).Voci.Count);

        (await EliminaAsync(mario, ids[0])).EnsureSuccessStatusCode();
        (await EliminaAsync(mario, ids[2])).EnsureSuccessStatusCode();

        Assert.Empty((await ElencoAsync(mario, "?stato=tutte")).Voci);
        Assert.Equal(0, await NumeroMovimentiAsync(mario));
    }

    [Fact]
    public async Task Con_la_ripartizione_il_gruppo_resta_a_carico_del_proprietario_anche_dopo_il_ricalcolo()
    {
        var mario = (await NuovaFamigliaAsync()).Mario;
        await ConfiguraAsync(mario);
        var ripartizione = $"/api/v1/abitazioni/{mario.Client.AbitazioneId}/ripartizione";
        var attiva = new ImpostazioniRipartizioneRichiesta(true, new DateOnly(2027, 1, 1));
        (await mario.Client.PutAsync(ripartizione, attiva)).EnsureSuccessStatusCode();
        var ids = await TreDebitiAsync(mario);
        var movimentoId = (await GruppoSaldatoAsync(mario, mario.Conto, ids)).Voci[0].MovimentoId!.Value;
        var movimento = await MovimentoAsync(mario, movimentoId);
        Assert.Equal(mario.Client.UtenteId, movimento.PagatoDaUtenteId);
        Assert.Equal(DivisioneSpesa.Personale, movimento.Divisione);

        (await mario.Client.PutAsync(ripartizione, new ImpostazioniRipartizioneRichiesta(false, null)))
            .EnsureSuccessStatusCode();
        (await AnnullaAsync(mario, ids[1], "voce")).EnsureSuccessStatusCode();

        movimento = await MovimentoAsync(mario, movimentoId);
        Assert.Equal(mario.Client.UtenteId, movimento.PagatoDaUtenteId);
        Assert.Equal(DivisioneSpesa.Personale, movimento.Divisione);
        var quote = await ConDbAsync(db => db.QuoteMovimenti.IgnoreQueryFilters()
            .Where(q => q.MovimentoId == movimentoId)
            .Select(q => q.Importo)
            .ToListAsync());
        Assert.Equal(62.50m, Assert.Single(quote));
        (await mario.Client.PutAsync(ripartizione, attiva)).EnsureSuccessStatusCode();
        var saldi = (await mario.Client.Http.GetFromJsonAsync<SaldiRipartizioneDto>(
            $"{ripartizione}/saldi", ClientAnagrafiche.Json))!;
        Assert.All(saldi.Membri, m => Assert.Equal(0m, m.Saldo));
    }
}
