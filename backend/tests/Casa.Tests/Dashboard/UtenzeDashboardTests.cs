using Casa.Api.Bollette;
using Casa.Api.Utenze;
using Casa.Domain;
using Casa.Tests.Bollette;
using Casa.Tests.Infrastruttura;

namespace Casa.Tests.Dashboard;

// 2.1 — Costo utenze ripartito per mese di competenza
public sealed class UtenzeDashboardTests(DatabaseFixture database) : DashboardTestBase(database)
{
    [Fact]
    public async Task Bolletta_bimestrale_ripartita_in_proporzione_ai_giorni()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();
        await casa.CreaBollettaAsync(BollettaLuce(luce.Id));

        var utenze = await casa.UtenzeAnnoAsync(2026);

        Assert.Equal(12, utenze.Mesi.Count);
        Assert.Equal(58.33m, utenze.Mesi[10].Totale);
        Assert.Equal(60.27m, utenze.Mesi[11].Totale);
        Assert.Equal(luce.Id, Assert.Single(utenze.Mesi[10].Utenze).UtenzaId);
        Assert.Equal(118.60m, utenze.Totale);
        var riepilogo = Assert.Single(utenze.Utenze);
        Assert.Equal("Luce casa", riepilogo.Nome);
        Assert.Equal(118.60m, riepilogo.Totale);
    }

    [Fact]
    public async Task Bolletta_a_cavallo_d_anno_divide_le_quote_tra_i_due_anni()
    {
        var casa = await NuovaCasaAsync();
        var gas = await casa.GasAsync();
        // 63 giorni: 17 a dicembre, 31 a gennaio, 15 a febbraio.
        await casa.BollettaAsync(gas.Id, new DateOnly(2026, 12, 15), new DateOnly(2027, 2, 15), 100m, consumo: 80m);

        var utenze = await casa.UtenzeAnnoAsync(2027);

        Assert.Equal(49.21m, utenze.Mesi[0].Totale);
        Assert.Equal(23.81m, utenze.Mesi[1].Totale);
        Assert.Equal(73.02m, utenze.Totale);
        Assert.Equal(26.98m, utenze.Mesi[11].TotaleAnnoPrecedente);
        Assert.Equal(0m, utenze.Mesi[11].Totale);
        Assert.Equal(26.98m, utenze.TotaleAnnoPrecedente);
    }

    [Fact]
    public async Task Bolletta_non_pagata_conta_comunque()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();
        await casa.BollettaAsync(luce.Id, new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 31), 70m);

        var utenze = await casa.UtenzeAnnoAsync(2027);

        Assert.Equal(70m, utenze.Mesi[2].Totale);
    }

    [Fact]
    public async Task Conguaglio_a_credito_riduce_il_costo_del_mese()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();
        var aprile1 = new DateOnly(2027, 4, 1);
        var aprile30 = new DateOnly(2027, 4, 30);
        await casa.BollettaAsync(luce.Id, aprile1, aprile30, 100m);
        await casa.BollettaAsync(luce.Id, aprile1, aprile30, -20m);

        var utenze = await casa.UtenzeAnnoAsync(2027);

        Assert.Equal(80m, utenze.Mesi[3].Totale);
        Assert.Equal(80m, Assert.Single(utenze.Mesi[3].Utenze).Importo);
    }

    // dashboard — Spese per categoria di utenza.
    [Fact]
    public async Task Le_categorie_sommano_al_totale_con_senza_categoria_in_coda()
    {
        var casa = await NuovaCasaAsync();
        var energia = Assert.Single(await casa.Client.CategorieUtenzaAsync()).Id;
        var luce = await casa.CreaUtenzaAsync(new UtenzaRichiesta("Luce casa", TipoUtenza.Luce, CategoriaUtenzaId: energia));
        var gas = await casa.CreaUtenzaAsync(new UtenzaRichiesta("Gas", TipoUtenza.Gas, CategoriaUtenzaId: energia));
        var fibra = await casa.InternetAsync();
        var dal = new DateOnly(2027, 1, 1);
        var al = new DateOnly(2027, 1, 31);
        await casa.BollettaAsync(luce.Id, dal, al, 700m);
        await casa.BollettaAsync(gas.Id, dal, al, 900m);
        await casa.BollettaAsync(fibra.Id, dal, al, 3000m);

        var utenze = await casa.UtenzeAnnoAsync(2027);

        Assert.Equal(
            [((int?)energia, "Spesa energetica", 1600m), (null, "Senza categoria", 3000m)],
            utenze.Categorie.Select(c => (c.Id, c.Nome, c.Totale)));
        Assert.Equal(utenze.Totale, utenze.Categorie.Sum(c => c.Totale));
        Assert.Equal(12, utenze.Categorie[0].Mesi.Count);
        Assert.Equal(1600m, utenze.Categorie[0].Mesi[0].Totale);
        Assert.Equal((int?)energia, utenze.Utenze.Single(u => u.Id == luce.Id).CategoriaUtenzaId);
        var costi = await casa.CostiUnitariAsync("?dal=2027-01&al=2027-01");
        Assert.Empty(costi.Serie);
    }

    [Fact]
    public async Task Conguagli_netti_con_quota_indicata_o_intera_bolletta_ripartiti_sui_mesi()
    {
        var casa = await NuovaCasaAsync();
        var energia = Assert.Single(await casa.Client.CategorieUtenzaAsync()).Id;
        var gas = await casa.CreaUtenzaAsync(new UtenzaRichiesta("Gas", TipoUtenza.Gas, CategoriaUtenzaId: energia));
        var gennaio = new DateOnly(2027, 1, 1);
        var fineGennaio = new DateOnly(2027, 1, 31);
        // Quota indicata su un periodo a cavallo d'anno: 17 giorni su 63 restano al 2026.
        await casa.CreaBollettaAsync(new BollettaRichiesta(
            gas.Id, new DateOnly(2026, 12, 15), new DateOnly(2027, 2, 15), 300m, fineGennaio,
            Conguaglio: true, QuotaConguaglio: 100m));
        await casa.BollettaAsync(gas.Id, gennaio, fineGennaio, -20m);
        await casa.CreaBollettaAsync(new BollettaRichiesta(gas.Id, gennaio, fineGennaio, 240m, fineGennaio, Conguaglio: true));
        await casa.BollettaAsync(gas.Id, gennaio, fineGennaio, 50m);

        var categoria = Assert.Single((await casa.UtenzeAnnoAsync(2027)).Categorie);

        Assert.Equal(73.02m + 220m, categoria.Conguagli);
        Assert.Equal(26.98m, categoria.ConguagliAnnoPrecedente);
    }

    [Fact]
    public async Task Categoria_con_dati_solo_l_anno_precedente_e_isolamento()
    {
        var casa = await NuovaCasaAsync("Anna");
        var altra = await NuovaCasaAsync("Mario");
        var energia = Assert.Single(await casa.Client.CategorieUtenzaAsync()).Id;
        var luce = await casa.CreaUtenzaAsync(new UtenzaRichiesta("Luce casa", TipoUtenza.Luce, CategoriaUtenzaId: energia));
        await casa.BollettaAsync(luce.Id, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31), 70m);
        var lucemare = await altra.LuceAsync();
        await altra.BollettaAsync(lucemare.Id, new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 31), 999m);

        var utenze = await casa.UtenzeAnnoAsync(2027);
        var intruso = await casa.Client.Http.GetAsync($"{altra.Dashboard("utenze")}?anno=2027");

        var categoria = Assert.Single(utenze.Categorie);
        Assert.Equal((0m, 70m), (categoria.Totale, categoria.TotaleAnnoPrecedente));
        Assert.Equal(70m, categoria.Mesi[2].TotaleAnnoPrecedente);
        Assert.Empty(utenze.Utenze);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, intruso.StatusCode);
    }

    [Fact]
    public async Task Dettaglio_per_utenza_nel_mese()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();
        var gas = await casa.GasAsync();
        var maggio1 = new DateOnly(2027, 5, 1);
        var maggio31 = new DateOnly(2027, 5, 31);
        await casa.BollettaAsync(luce.Id, maggio1, maggio31, 40m);
        await casa.BollettaAsync(gas.Id, maggio1, maggio31, 25m);

        var utenze = await casa.UtenzeAnnoAsync(2027);

        var maggio = utenze.Mesi[4];
        Assert.Equal(65m, maggio.Totale);
        Assert.Equal([luce.Id, gas.Id], maggio.Utenze.Select(u => u.UtenzaId));
        Assert.Equal(["Luce casa", "Gas"], utenze.Utenze.Select(u => u.Nome));
    }
}
