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
