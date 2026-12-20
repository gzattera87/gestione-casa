using System.Net;
using System.Net.Http.Json;
using Casa.Api.Anagrafiche;
using Casa.Api.Bollette;
using Casa.Api.Movimenti;
using Casa.Api.Utenze;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Soglie;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.Bollette;

public sealed class BolletteTests(DatabaseFixture database) : BolletteTestBase(database)
{
    private static DateOnly Oggi => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task Bolletta_luce_calcola_costo_unitario_e_nasce_da_pagare()
    {
        var casa = await NuovaCasaAsync("Anna");
        var luce = await casa.LuceAsync();

        var risposta = await casa.Client.PostAsync(casa.Bollette(), BollettaLuce(luce.Id));

        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        var bolletta = (await risposta.Content.ReadFromJsonAsync<BollettaDto>(ClientAnagrafiche.Json))!;
        Assert.True(bolletta.Id > 0);
        Assert.Equal($"{casa.Bollette()}/{bolletta.Id}", risposta.Headers.Location?.ToString());
        Assert.Equal(0.2824m, bolletta.CostoUnitario);
        Assert.Equal(UnitaMisura.kWh, bolletta.UnitaMisura);
        Assert.Equal("Luce casa", bolletta.UtenzaNome);
        Assert.Equal("Anna", bolletta.CreatoDaNome);
        Assert.Null(bolletta.DataPagamento);
        Assert.Null(bolletta.MovimentoId);
        Assert.False(bolletta.ACredito);
        Assert.Empty(bolletta.Avvisi);
        Assert.NotEqual(StatoBolletta.Pagata, bolletta.Stato);
    }

    [Fact]
    public async Task Periodo_non_valido_risponde_400()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();

        var risposta = await casa.Client.PostAsync(casa.Bollette(), BollettaLuce(luce.Id) with { PeriodoAl = Novembre1.AddDays(-1) });

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        var problema = await risposta.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("periodoAl", problema!.Errors.Keys);
    }

    [Fact]
    public async Task Importo_zero_risponde_400()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();

        var risposta = await casa.Client.PostAsync(casa.Bollette(), BollettaLuce(luce.Id, importo: 0m));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Bolletta_internet_senza_consumo_non_ha_costo_unitario()
    {
        var casa = await NuovaCasaAsync();
        var internet = await casa.CreaUtenzaAsync(new UtenzaRichiesta("Fibra", TipoUtenza.Internet));

        var bolletta = await casa.CreaBollettaAsync(new BollettaRichiesta(internet.Id, Novembre1, new DateOnly(2026, 11, 30), 29.90m, Gennaio20));

        Assert.Null(bolletta.Consumo);
        Assert.Null(bolletta.CostoUnitario);
        Assert.Equal(UnitaMisura.Nessuna, bolletta.UnitaMisura);
    }

    [Fact]
    public async Task Conguaglio_a_credito_e_accettato_e_segnalato()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();

        var bolletta = await casa.CreaBollettaAsync(BollettaLuce(luce.Id, importo: -35.20m));

        Assert.True(bolletta.ACredito);
        Assert.Equal(-35.20m, bolletta.Importo);
    }

    // bollette — Bolletta di conguaglio e quota di conguaglio.
    [Theory]
    [InlineData(240, true, null, true, null)]
    [InlineData(-20, false, null, true, null)]
    [InlineData(300, true, 120, true, 120)]
    [InlineData(80, true, -30, true, -30)]
    [InlineData(-20, false, -5, true, -5)]
    [InlineData(100, false, 40, false, null)]
    [InlineData(100, false, 0, false, null)]
    public async Task Conguaglio_e_quota_salvati_secondo_le_regole(
        int importo, bool richiesto, int? quota, bool conguaglio, int? quotaSalvata)
    {
        var casa = await NuovaCasaAsync();
        var gas = await casa.CreaUtenzaAsync(new UtenzaRichiesta("Gas", TipoUtenza.Gas));

        var creata = await casa.CreaBollettaAsync(
            BollettaLuce(gas.Id, importo) with { Conguaglio = richiesto, QuotaConguaglio = quota });
        var letta = await casa.BollettaAsync(creata.Id);

        Assert.Equal((conguaglio, (decimal?)quotaSalvata, (decimal)importo), (letta.Conguaglio, letta.QuotaConguaglio, letta.Importo));
        Assert.Equal(letta.Conguaglio, Assert.Single(await casa.ElencoAsync()).Conguaglio);
    }

    [Fact]
    public async Task Quota_zero_risponde_400_sul_campo_quotaConguaglio()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();

        var risposta = await casa.Client.PostAsync(
            casa.Bollette(), BollettaLuce(luce.Id) with { Conguaglio = true, QuotaConguaglio = 0m });

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        Assert.Contains("\"quotaConguaglio\"", await risposta.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(100)]
    [InlineData(120)]
    public async Task Quota_pari_o_superiore_all_importo_risponde_400_e_non_salva(int quota)
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();

        var risposta = await casa.Client.PostAsync(
            casa.Bollette(), BollettaLuce(luce.Id, 100m) with { Conguaglio = true, QuotaConguaglio = quota });

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        Assert.Contains("\"quotaConguaglio\"", await risposta.Content.ReadAsStringAsync());
        Assert.Empty(await casa.ElencoAsync());
    }

    // bollette — Importo del movimento di pagamento: la quota di conguaglio positiva si sottrae.
    [Theory]
    [InlineData(300, 120, TipoMovimento.Uscita, 180)]
    [InlineData(240, null, TipoMovimento.Uscita, 240)]
    [InlineData(80, -30, TipoMovimento.Uscita, 80)]
    [InlineData(-20, null, TipoMovimento.Entrata, 20)]
    public async Task Pagamento_di_un_conguaglio_registra_l_importo_meno_la_quota(
        int importo, int? quota, TipoMovimento tipo, int atteso)
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();
        var bolletta = await casa.CreaBollettaAsync(
            BollettaLuce(luce.Id, importo) with { Conguaglio = true, QuotaConguaglio = quota });

        (await casa.PagaAsync(bolletta.Id, Gennaio18, casa.Conto)).EnsureSuccessStatusCode();

        var movimento = Assert.Single((await casa.MeseAsync(2027, 1)).Movimenti);
        Assert.Equal((tipo, (decimal)atteso), (movimento.Tipo, movimento.Importo));
        Assert.Equal((decimal)importo, (await casa.BollettaAsync(bolletta.Id)).Importo);
    }

    [Fact]
    public async Task Pagamento_di_una_bolletta_di_un_altra_abitazione_risponde_404_senza_movimenti()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        var luce = await mare.LuceAsync();
        var bolletta = await mare.CreaBollettaAsync(
            BollettaLuce(luce.Id, 300m) with { Conguaglio = true, QuotaConguaglio = 120m });

        var risposta = await milano.PagaAsync(bolletta.Id, Gennaio18, milano.Conto);

        Assert.Equal(HttpStatusCode.NotFound, risposta.StatusCode);
        Assert.Empty((await milano.MeseAsync(2027, 1)).Movimenti);
        Assert.Empty((await mare.MeseAsync(2027, 1)).Movimenti);
    }

    [Fact]
    public async Task Conguaglio_su_bolletta_pagata_aggiorna_il_movimento()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();
        var richiesta = BollettaLuce(luce.Id, 300m);
        var creata = await casa.CreaBollettaAsync(richiesta);
        (await casa.PagaAsync(creata.Id, Gennaio18, casa.Conto)).EnsureSuccessStatusCode();
        var prima = await casa.BollettaAsync(creata.Id);
        var url = $"{casa.Bollette()}/{creata.Id}";

        (await casa.Client.PutAsync(url, richiesta with { Conguaglio = true, QuotaConguaglio = 120m })).EnsureSuccessStatusCode();
        var segnata = await casa.BollettaAsync(creata.Id);
        var conQuota = Assert.Single((await casa.MeseAsync(2027, 1)).Movimenti).Importo;
        (await casa.Client.PutAsync(url, richiesta)).EnsureSuccessStatusCode();
        var senzaQuota = Assert.Single((await casa.MeseAsync(2027, 1)).Movimenti).Importo;
        var tolta = await casa.BollettaAsync(creata.Id);

        Assert.Equal((180m, 300m), (conQuota, senzaQuota));
        Assert.Equal((true, 120m), (segnata.Conguaglio, segnata.QuotaConguaglio));
        Assert.Equal((prima.Importo, prima.MovimentoId, prima.Stato), (segnata.Importo, segnata.MovimentoId, segnata.Stato));
        Assert.Equal((false, (decimal?)null), (tolta.Conguaglio, tolta.QuotaConguaglio));
    }

    [Fact]
    public async Task Conguaglio_di_una_bolletta_di_un_altra_abitazione_risponde_404()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        var luce = await mare.LuceAsync();
        var bolletta = await mare.CreaBollettaAsync(BollettaLuce(luce.Id));

        var risposta = await milano.Client.PutAsync(
            $"{milano.Bollette()}/{bolletta.Id}", BollettaLuce(luce.Id) with { Conguaglio = true });

        Assert.Equal(HttpStatusCode.NotFound, risposta.StatusCode);
        Assert.False((await mare.BollettaAsync(bolletta.Id)).Conguaglio);
    }

    [Fact]
    public async Task Periodo_sovrapposto_salva_con_avviso()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();
        var gas = await casa.CreaUtenzaAsync(new UtenzaRichiesta("Gas", TipoUtenza.Gas));
        await casa.CreaBollettaAsync(BollettaLuce(luce.Id));

        var sovrapposta = await casa.CreaBollettaAsync(BollettaLuce(luce.Id) with
        {
            PeriodoDal = new DateOnly(2026, 12, 15),
            PeriodoAl = new DateOnly(2027, 2, 15),
        });
        var altraUtenza = await casa.CreaBollettaAsync(BollettaLuce(gas.Id));

        Assert.Contains("sovrappone", Assert.Single(sovrapposta.Avvisi));
        Assert.Empty(altraUtenza.Avvisi);
        Assert.Equal(3, (await casa.ElencoAsync()).Count);
    }

    // 4.1 — Pagamento crea movimento corretto; annullamento lo elimina
    [Fact]
    public async Task Pagamento_crea_il_movimento_di_uscita_collegato_e_l_annullamento_lo_elimina()
    {
        var casa = await NuovaCasaAsync("Anna");
        var luce = await casa.LuceAsync();
        var bolletta = await casa.CreaBollettaAsync(BollettaLuce(luce.Id));

        var risposta = await casa.PagaAsync(bolletta.Id, Gennaio18, casa.Conto);

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var pagata = (await risposta.Content.ReadFromJsonAsync<BollettaDto>(ClientAnagrafiche.Json))!;
        Assert.Equal(StatoBolletta.Pagata, pagata.Stato);
        Assert.Equal(Gennaio18, pagata.DataPagamento);
        Assert.Equal("Conto corrente", pagata.ModalitaPagamentoNome);

        var movimento = Assert.Single((await casa.MeseAsync(2027, 1)).Movimenti);
        Assert.Equal(pagata.MovimentoId, movimento.Id);
        Assert.Equal(TipoMovimento.Uscita, movimento.Tipo);
        Assert.Equal(118.60m, movimento.Importo);
        Assert.Equal(Gennaio18, movimento.Data);
        Assert.Equal("Utenze", movimento.CategoriaNome);
        Assert.Equal(casa.Conto, movimento.ModalitaPagamentoId);
        Assert.Equal("Bolletta Luce casa 01/11/2026–31/12/2026", movimento.Descrizione);
        Assert.Equal(bolletta.Id, movimento.BollettaId);
        Assert.Equal(casa.Client.UtenteId, movimento.CreatoDaUtenteId);

        var dueVolte = await casa.PagaAsync(bolletta.Id, Gennaio18, casa.Conto);
        Assert.Equal(HttpStatusCode.Conflict, dueVolte.StatusCode);

        var annulla = await casa.Client.Http.DeleteAsync($"{casa.Bollette()}/{bolletta.Id}/pagamento");

        Assert.Equal(HttpStatusCode.OK, annulla.StatusCode);
        var daPagare = await casa.BollettaAsync(bolletta.Id);
        Assert.NotEqual(StatoBolletta.Pagata, daPagare.Stato);
        Assert.Null(daPagare.DataPagamento);
        Assert.Null(daPagare.MovimentoId);
        Assert.Empty((await casa.MeseAsync(2027, 1)).Movimenti);
    }


    // Avviso soglia sulla categoria "Utenze" al pagamento.
    [Fact]
    public async Task Pagamento_bolletta_restituisce_l_avviso_di_soglia_superata_su_Utenze()
    {
        var casa = await NuovaCasaAsync("Anna");
        await casa.ImpostaSoglieAsync("Utenze", new SogliaSpesaRichiesta(PeriodoSoglia.Mensile, 150m, 100));
        await casa.UscitaAsync(41.40m, new DateOnly(2027, 1, 5), categoria: "Utenze");
        var luce = await casa.LuceAsync();
        var bolletta = await casa.CreaBollettaAsync(BollettaLuce(luce.Id));

        var risposta = await casa.PagaAsync(bolletta.Id, Gennaio18, casa.Conto);

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var pagata = (await risposta.Content.ReadFromJsonAsync<BollettaDto>(ClientAnagrafiche.Json))!;
        Assert.Equal(StatoBolletta.Pagata, pagata.Stato);
        var avviso = Assert.Single(pagata.AvvisiSoglia);
        Assert.Equal("Utenze", avviso.CategoriaNome);
        Assert.Equal(160m, avviso.Speso);
        Assert.True(avviso.Superata);

        // Il dettaglio non ricalcola gli avvisi soglia.
        Assert.Empty((await casa.BollettaAsync(bolletta.Id)).AvvisiSoglia);
    }

    // 4.2 — Conguaglio negativo → movimento di entrata
    [Fact]
    public async Task Pagamento_di_un_conguaglio_a_credito_crea_un_entrata_su_rimborsi_utenze()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();
        var bolletta = await casa.CreaBollettaAsync(BollettaLuce(luce.Id, importo: -35.20m));

        (await casa.PagaAsync(bolletta.Id, Gennaio18, casa.Conto)).EnsureSuccessStatusCode();

        var movimento = Assert.Single((await casa.MeseAsync(2027, 1)).Movimenti);
        Assert.Equal(TipoMovimento.Entrata, movimento.Tipo);
        Assert.Equal(35.20m, movimento.Importo);
        Assert.Equal("Rimborsi utenze", movimento.CategoriaNome);
    }

    [Fact]
    public async Task Correzione_importo_di_bolletta_pagata_aggiorna_il_movimento()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();
        var bolletta = await casa.CreaBollettaAsync(BollettaLuce(luce.Id));
        (await casa.PagaAsync(bolletta.Id, Gennaio18, casa.Conto)).EnsureSuccessStatusCode();

        var risposta = await casa.Client.PutAsync($"{casa.Bollette()}/{bolletta.Id}", BollettaLuce(luce.Id, importo: 116.80m));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var movimento = Assert.Single((await casa.MeseAsync(2027, 1)).Movimenti);
        Assert.Equal(116.80m, movimento.Importo);
        Assert.Equal(TipoMovimento.Uscita, movimento.Tipo);
        Assert.Equal(Gennaio18, movimento.Data);

        // Diventa un conguaglio a credito: il movimento cambia verso e categoria.
        await casa.Client.PutAsync($"{casa.Bollette()}/{bolletta.Id}", BollettaLuce(luce.Id, importo: -10m));
        movimento = Assert.Single((await casa.MeseAsync(2027, 1)).Movimenti);
        Assert.Equal(TipoMovimento.Entrata, movimento.Tipo);
        Assert.Equal(10m, movimento.Importo);
        Assert.Equal("Rimborsi utenze", movimento.CategoriaNome);
    }

    [Fact]
    public async Task Eliminare_una_bolletta_pagata_elimina_anche_il_movimento()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();
        var bolletta = await casa.CreaBollettaAsync(BollettaLuce(luce.Id));
        (await casa.PagaAsync(bolletta.Id, Gennaio18, casa.Conto)).EnsureSuccessStatusCode();

        var risposta = await casa.Client.Http.DeleteAsync($"{casa.Bollette()}/{bolletta.Id}");

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.Empty(await casa.ElencoAsync());
        Assert.Empty((await casa.MeseAsync(2027, 1)).Movimenti);
    }

    // 4.5 — Movimento collegato non eliminabile da /movimenti (409)
    [Fact]
    public async Task Movimento_collegato_non_si_elimina_ne_si_modifica_da_movimenti()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();
        var bolletta = await casa.CreaBollettaAsync(BollettaLuce(luce.Id));
        var pagata = (await (await casa.PagaAsync(bolletta.Id, Gennaio18, casa.Conto)).Content.ReadFromJsonAsync<BollettaDto>(ClientAnagrafiche.Json))!;
        var url = $"{casa.Movimenti}/{pagata.MovimentoId}";

        var elimina = await casa.Client.Http.DeleteAsync(url);
        var modifica = await casa.Client.PutAsync(url, new MovimentoRichiesta(
            TipoMovimento.Uscita, Gennaio18, 1m, casa.Categoria("Utenze"), casa.Conto));

        Assert.Equal(HttpStatusCode.Conflict, elimina.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, modifica.StatusCode);
        var problema = await elimina.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Contains("annullane il pagamento", problema!.Detail);
        Assert.Equal(118.60m, Assert.Single((await casa.MeseAsync(2027, 1)).Movimenti).Importo);
    }

    // 4.3 — Stato: in scadenza (7 gg), scaduta, pagata — ordinamento e filtro dell'elenco
    [Fact]
    public async Task Elenco_mette_in_cima_scadute_e_in_scadenza_e_filtra_per_stato_utenza_e_anno()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();
        var gas = await casa.CreaUtenzaAsync(new UtenzaRichiesta("Gas", TipoUtenza.Gas));
        BollettaRichiesta Con(int utenzaId, DateOnly scadenza, int annoPeriodo = 2026) =>
            new(utenzaId, new DateOnly(annoPeriodo, 1, 1), new DateOnly(annoPeriodo, 1, 31), 10m, scadenza);

        var futuraLontana = await casa.CreaBollettaAsync(Con(luce.Id, Oggi.AddDays(60)));
        var futura = await casa.CreaBollettaAsync(Con(luce.Id, Oggi.AddDays(30)));
        var inScadenza = await casa.CreaBollettaAsync(Con(gas.Id, Oggi.AddDays(7)));
        var scaduta = await casa.CreaBollettaAsync(Con(luce.Id, Oggi.AddDays(-3), annoPeriodo: 2025));
        var pagata = await casa.CreaBollettaAsync(Con(gas.Id, Oggi.AddDays(-40)));
        (await casa.PagaAsync(pagata.Id, Oggi.AddDays(-41), casa.Conto)).EnsureSuccessStatusCode();

        var elenco = await casa.ElencoAsync();

        Assert.Equal([scaduta.Id, inScadenza.Id, futuraLontana.Id, futura.Id, pagata.Id], elenco.Select(b => b.Id));
        Assert.Equal(
            [StatoBolletta.Scaduta, StatoBolletta.InScadenza, StatoBolletta.DaPagare, StatoBolletta.DaPagare, StatoBolletta.Pagata],
            elenco.Select(b => b.Stato));

        Assert.Equal([scaduta.Id], (await casa.ElencoAsync("?stato=Scaduta")).Select(b => b.Id));
        Assert.Equal([inScadenza.Id], (await casa.ElencoAsync("?stato=InScadenza")).Select(b => b.Id));
        Assert.Equal([pagata.Id], (await casa.ElencoAsync("?stato=Pagata")).Select(b => b.Id));
        Assert.Equal([inScadenza.Id, pagata.Id], (await casa.ElencoAsync($"?utenzaId={gas.Id}")).Select(b => b.Id));
        Assert.Equal([scaduta.Id], (await casa.ElencoAsync("?anno=2025")).Select(b => b.Id));
    }

    // 4.6 — Isolamento: bolletta di altra abitazione → 404, nessun movimento creato
    [Fact]
    public async Task Pagamento_di_bolletta_di_un_altra_abitazione_risponde_404_senza_movimenti()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        var luceMare = await mare.LuceAsync();
        var bollettaMare = await mare.CreaBollettaAsync(BollettaLuce(luceMare.Id));

        var paga = await milano.PagaAsync(bollettaMare.Id, Gennaio18, milano.Conto);
        var leggi = await milano.Client.Http.GetAsync($"{milano.Bollette()}/{bollettaMare.Id}");
        var modifica = await milano.Client.PutAsync($"{milano.Bollette()}/{bollettaMare.Id}", BollettaLuce(luceMare.Id));
        var elimina = await milano.Client.Http.DeleteAsync($"{milano.Bollette()}/{bollettaMare.Id}");
        var annulla = await milano.Client.Http.DeleteAsync($"{milano.Bollette()}/{bollettaMare.Id}/pagamento");

        Assert.Equal(HttpStatusCode.NotFound, paga.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, leggi.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, modifica.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, elimina.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, annulla.StatusCode);
        Assert.Equal(0, await ConDbAsync(db => db.Movimenti.IgnoreQueryFilters()
            .CountAsync(m => m.AbitazioneId == milano.Client.AbitazioneId || m.AbitazioneId == mare.Client.AbitazioneId)));
        Assert.Null((await mare.BollettaAsync(bollettaMare.Id)).DataPagamento);
    }

    [Fact]
    public async Task Bolletta_su_utenza_di_un_altra_abitazione_risponde_400()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        var luceMare = await mare.LuceAsync();

        var risposta = await milano.Client.PostAsync(milano.Bollette(), BollettaLuce(luceMare.Id));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    // 4.7 — Pagamento con modalità di altra abitazione → 400
    [Fact]
    public async Task Pagamento_con_modalita_di_un_altra_abitazione_risponde_400()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        var luce = await milano.LuceAsync();
        var bolletta = await milano.CreaBollettaAsync(BollettaLuce(luce.Id));

        var risposta = await milano.PagaAsync(bolletta.Id, Gennaio18, mare.Conto);

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        var problema = await risposta.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("modalitaPagamentoId", problema!.Errors.Keys);
        Assert.Null((await milano.BollettaAsync(bolletta.Id)).DataPagamento);
        Assert.Empty((await milano.MeseAsync(2027, 1)).Movimenti);
    }

    // bollette — Il movimento del pagamento riporta il fornitore dell'utenza.
    [Fact]
    public async Task Pagamento_riporta_il_fornitore_dell_utenza()
    {
        var casa = await NuovaCasaAsync();
        var energiaX = await casa.Client.CreaFornitoreAsync("EnergiaX");
        var luce = await casa.LuceAsync(fornitoreId: energiaX.Id);
        var bolletta = await casa.CreaBollettaAsync(BollettaLuce(luce.Id));

        var pagata = (await (await casa.PagaAsync(bolletta.Id, Gennaio18, casa.Conto))
            .Content.ReadFromJsonAsync<BollettaDto>(ClientAnagrafiche.Json))!;

        var movimento = Assert.Single((await casa.MeseAsync(2027, 1)).Movimenti);
        Assert.Equal(pagata.MovimentoId, movimento.Id);
        Assert.Equal((energiaX.Id, "EnergiaX"), (movimento.FornitoreId, movimento.FornitoreNome));
        Assert.Equal("Bolletta Luce casa 01/11/2026–31/12/2026", movimento.Descrizione);
    }

    [Fact]
    public async Task Pagamento_di_un_utenza_senza_fornitore_non_riporta_alcun_fornitore()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();
        var bolletta = await casa.CreaBollettaAsync(BollettaLuce(luce.Id));

        (await casa.PagaAsync(bolletta.Id, Gennaio18, casa.Conto)).EnsureSuccessStatusCode();

        var movimento = Assert.Single((await casa.MeseAsync(2027, 1)).Movimenti);
        Assert.Null(movimento.FornitoreId);
        Assert.Null(movimento.FornitoreNome);
    }

    [Fact]
    public async Task Bolletta_inserita_a_mano_non_ha_ricorrenza()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();

        var bolletta = await casa.CreaBollettaAsync(BollettaLuce(luce.Id));

        Assert.Null(bolletta.MovimentoRicorrenteId);
        Assert.Null(bolletta.MovimentoRicorrenteNome);
    }
}
