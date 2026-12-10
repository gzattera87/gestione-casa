using System.Net;
using System.Net.Http.Json;
using Casa.Api.Dashboard;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Bollette;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;

namespace Casa.Tests.Dashboard;

// 4.1 — entrate dell'anno per mese e categoria
public sealed class EntrateTests(DatabaseFixture database) : VisibilitaEntrateTestBase(database)
{
    private static async Task<EntrateAnnoDto> EntrateAsync(CasaDiProva casa, int anno) =>
        (await casa.Client.Http.GetFromJsonAsync<EntrateAnnoDto>($"{casa.Dashboard("entrate")}?anno={anno}", ClientAnagrafiche.Json))!;

    private static Dictionary<string, decimal> PerCategoria(EntrateAnnoDto entrate) =>
        entrate.Categorie.ToDictionary(c => c.Nome, c => c.Totale);

    [Fact]
    public async Task Ognuno_vede_le_entrate_sue_e_condivise()
    {
        var f = await NuovaFamigliaAsync();
        await f.Mario.EntrataAsync(2100m, Gennaio10, modalita: f.BonificoMario);
        await f.Mario.EntrataAsync(150m, Gennaio10, "Altre entrate");
        await f.Anna.EntrataAsync(1800m, Gennaio10, modalita: f.BonificoAnna);

        var mario = await EntrateAsync(f.Mario, 2027);
        var anna = await EntrateAsync(f.Anna, 2027);

        Assert.Equal(12, mario.Mesi.Count);
        Assert.Equal((2250m, 2250m), (mario.Mesi[0].Totale, mario.Totale));
        Assert.Equal(new Dictionary<string, decimal> { ["Stipendio"] = 2100m, ["Altre entrate"] = 150m }, PerCategoria(mario));
        Assert.Equal((1950m, 1950m), (anna.Mesi[0].Totale, anna.Totale));
        Assert.Equal(new Dictionary<string, decimal> { ["Stipendio"] = 1800m, ["Altre entrate"] = 150m }, PerCategoria(anna));
    }

    [Fact]
    public async Task Uscite_e_giroconti_sono_esclusi()
    {
        var casa = await NuovaCasaAsync();
        await casa.EntrataAsync(150m, Gennaio10);
        await casa.UscitaAsync(300m, Gennaio10);
        await casa.GirocontoAsync(500m, Gennaio10, casa.Conto, casa.Contanti);

        var entrate = await EntrateAsync(casa, 2027);

        Assert.Equal(150m, entrate.Mesi[0].Totale);
        Assert.Equal(150m, entrate.Totale);
    }

    [Fact]
    public async Task Confronto_con_l_anno_precedente()
    {
        var f = await NuovaFamigliaAsync();
        var gennaio2026 = new DateOnly(2026, 1, 10);
        await f.Mario.EntrataAsync(1900m, gennaio2026, modalita: f.BonificoMario);
        await f.Mario.EntrataAsync(100m, gennaio2026);
        await f.Anna.EntrataAsync(1700m, gennaio2026, modalita: f.BonificoAnna);
        await f.Mario.EntrataAsync(2100m, Gennaio10, modalita: f.BonificoMario);

        var entrate = await EntrateAsync(f.Mario, 2027);

        Assert.Equal(2000m, entrate.Mesi[0].TotaleAnnoPrecedente);
        Assert.Equal((2100m, 2000m), (entrate.Totale, entrate.TotaleAnnoPrecedente));
    }

    [Fact]
    public async Task Il_rimborso_di_una_bolletta_conta_per_tutti()
    {
        var f = await NuovaFamigliaAsync();
        var luce = await f.Mario.LuceAsync();
        var conguaglio = await f.Mario.CreaBollettaAsync(BollettaLuce(luce.Id, -20m));
        (await f.Mario.PagaAsync(conguaglio.Id, new DateOnly(2027, 3, 10), f.BonificoMario)).EnsureSuccessStatusCode();

        foreach (var casa in new[] { f.Mario, f.Anna })
        {
            var entrate = await EntrateAsync(casa, 2027);

            Assert.Equal(20m, entrate.Mesi[2].Totale);
            Assert.Equal(20m, PerCategoria(entrate)["Rimborsi utenze"]);
        }
    }

    [Fact]
    public async Task Anno_non_valido_risponde_400()
    {
        var casa = await NuovaCasaAsync();

        var risposta = await casa.Client.Http.GetAsync($"{casa.Dashboard("entrate")}?anno=1850");

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        Assert.Equal("application/problem+json", risposta.Content.Headers.ContentType?.MediaType);
    }
}
