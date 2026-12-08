using System.Net;
using Casa.Domain;
using Casa.Tests.Bollette;
using Casa.Tests.Infrastruttura;

namespace Casa.Tests.Dashboard;

// 2.2 — Costo unitario nel tempo
public sealed class CostiUnitariTests(DatabaseFixture database) : DashboardTestBase(database)
{
    [Fact]
    public async Task Andamento_luce_e_gas_una_serie_per_utenza()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();
        var gas = await casa.GasAsync();
        await casa.CreaBollettaAsync(BollettaLuce(luce.Id));
        await casa.BollettaAsync(luce.Id, new DateOnly(2027, 1, 1), new DateOnly(2027, 2, 28), 110m, consumo: 400m);
        await casa.BollettaAsync(luce.Id, new DateOnly(2026, 9, 1), new DateOnly(2026, 10, 31), 100m, consumo: 380m);
        await casa.BollettaAsync(gas.Id, new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 31), 240m, consumo: 200m);
        await casa.BollettaAsync(gas.Id, new DateOnly(2027, 1, 1), new DateOnly(2027, 2, 28), 300m, consumo: 260m);

        var costi = await casa.CostiUnitariAsync("?dal=2026-01&al=2027-12");

        Assert.Equal("2026-01", costi.Dal);
        Assert.Equal("2027-12", costi.Al);
        Assert.Equal(2, costi.Serie.Count);
        var serieLuce = costi.Serie.Single(s => s.UtenzaId == luce.Id);
        Assert.Equal(UnitaMisura.kWh, serieLuce.UnitaMisura);
        Assert.Equal(3, serieLuce.Punti.Count);
        // Ordinati per periodo.
        Assert.Equal([new DateOnly(2026, 9, 1), Novembre1, new DateOnly(2027, 1, 1)], serieLuce.Punti.Select(p => p.PeriodoDal));
        var novembre = serieLuce.Punti[1];
        Assert.Equal(0.2824m, novembre.CostoUnitario);
        Assert.Equal(420m, novembre.Consumo);
        Assert.Equal(118.60m, novembre.Importo);
        Assert.Equal(Dicembre31, novembre.PeriodoAl);
        var serieGas = costi.Serie.Single(s => s.UtenzaId == gas.Id);
        Assert.Equal(UnitaMisura.Smc, serieGas.UnitaMisura);
        Assert.Equal(2, serieGas.Punti.Count);
        Assert.Equal(1.2m, serieGas.Punti[0].CostoUnitario);
    }

    [Fact]
    public async Task Bollette_senza_consumo_o_a_credito_sono_escluse()
    {
        var casa = await NuovaCasaAsync();
        var internet = await casa.InternetAsync();
        var gas = await casa.GasAsync();
        await casa.BollettaAsync(internet.Id, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31), 29.90m);
        await casa.BollettaAsync(gas.Id, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31), -15m, consumo: 10m);

        var costi = await casa.CostiUnitariAsync("?dal=2027-01&al=2027-01");

        Assert.Empty(costi.Serie);
    }

    [Fact]
    public async Task Il_periodo_deve_terminare_nell_intervallo()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();
        await casa.CreaBollettaAsync(BollettaLuce(luce.Id)); // termina il 31/12/2026

        var dentro = await casa.CostiUnitariAsync("?dal=2026-12&al=2026-12");
        var fuori = await casa.CostiUnitariAsync("?dal=2027-01&al=2027-03");

        Assert.Single(Assert.Single(dentro.Serie).Punti);
        Assert.Empty(fuori.Serie);
    }

    [Fact]
    public async Task Senza_intervallo_usa_gli_ultimi_24_mesi()
    {
        var casa = await NuovaCasaAsync();
        var oggi = DateTime.UtcNow;
        var questoMese = new DateOnly(oggi.Year, oggi.Month, 1);

        var costi = await casa.CostiUnitariAsync("");

        Assert.Equal(questoMese.ToString("yyyy-MM"), costi.Al);
        Assert.Equal(questoMese.AddMonths(-23).ToString("yyyy-MM"), costi.Dal);
    }

    [Theory]
    [InlineData("?dal=2027-06&al=2027-01")]
    [InlineData("?dal=giugno")]
    [InlineData("?al=2027-13")]
    public async Task Intervallo_non_valido_risponde_400(string query)
    {
        var casa = await NuovaCasaAsync();

        var risposta = await casa.Client.Http.GetAsync(casa.Dashboard("costi-unitari") + query);

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }
}
