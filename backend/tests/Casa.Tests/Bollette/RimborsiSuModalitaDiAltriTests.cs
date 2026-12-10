using System.Net;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;

namespace Casa.Tests.Bollette;

// 2.3 — la regola sulle modalità delle entrate non vale per i rimborsi delle bollette
public sealed class RimborsiSuModalitaDiAltriTests(DatabaseFixture database) : VisibilitaEntrateTestBase(database)
{
    [Fact]
    public async Task Il_rimborso_si_incassa_anche_sulla_modalita_di_un_altro_membro()
    {
        var f = await NuovaFamigliaAsync();
        var luce = await f.Anna.LuceAsync();
        var conguaglio = await f.Anna.CreaBollettaAsync(BollettaLuce(luce.Id, -20m));

        var risposta = await f.Anna.PagaAsync(conguaglio.Id, Gennaio18, f.BonificoMario);

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var rimborso = Assert.Single((await f.Anna.MeseAsync(2027, 1)).Movimenti);
        Assert.Equal((20m, f.BonificoMario), (rimborso.Importo, rimborso.ModalitaPagamentoId));
    }
}
