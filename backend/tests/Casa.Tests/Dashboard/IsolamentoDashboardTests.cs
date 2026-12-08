using System.Net;
using Casa.Api.Movimenti;
using Casa.Domain;
using Casa.Tests.Bollette;
using Casa.Tests.Infrastruttura;

namespace Casa.Tests.Dashboard;

// 2.3 — Isolamento delle statistiche tra abitazioni
public sealed class IsolamentoDashboardTests(DatabaseFixture database) : DashboardTestBase(database)
{
    [Theory]
    [InlineData("spese")]
    [InlineData("utenze")]
    [InlineData("costi-unitari")]
    public async Task Non_membro_risponde_404(string risorsa)
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");

        var risposta = await milano.Client.Http.GetAsync(mare.Dashboard(risorsa));

        Assert.Equal(HttpStatusCode.NotFound, risposta.StatusCode);
    }

    [Fact]
    public async Task Le_statistiche_riguardano_solo_l_abitazione_della_rotta()
    {
        // Mario è membro di "Casa Milano" (la sua) e di "Casa al mare" (di Anna).
        var milano = await NuovaCasaAsync("Mario");
        var mare = await NuovaCasaAsync("Anna");
        var marioAlMare = await AggiungiMembroAsync(mare, "Mario al mare");

        await milano.UscitaAsync(100m, Gennaio10, "Casa");
        var luceMilano = await milano.LuceAsync();
        await milano.BollettaAsync(luceMilano.Id, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31), 50m, consumo: 200m);

        (await marioAlMare.PostAsync(mare.Movimenti, new MovimentoRichiesta(
            TipoMovimento.Uscita, Gennaio10, 999m, mare.Categoria("Trasporti"), mare.Conto))).EnsureSuccessStatusCode();
        await mare.UscitaAsync(500m, Gennaio10);
        var luceMare = await mare.LuceAsync("Luce mare");
        await mare.BollettaAsync(luceMare.Id, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31), 70m, consumo: 100m);

        var spese = await milano.SpeseAsync(2027);
        var utenze = await milano.UtenzeAnnoAsync(2027);
        var costi = await milano.CostiUnitariAsync("?dal=2027-01&al=2027-01");

        Assert.Equal(100m, spese.Totale);
        Assert.Equal(milano.Categoria("Casa"), Assert.Single(spese.Categorie).Id);
        Assert.Equal(milano.Client.UtenteId, Assert.Single(spese.Membri).UtenteId);
        Assert.Equal(50m, utenze.Totale);
        Assert.Equal(luceMilano.Id, Assert.Single(utenze.Utenze).Id);
        Assert.Equal(luceMilano.Id, Assert.Single(costi.Serie).UtenzaId);
    }
}
