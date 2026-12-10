using Casa.Api.Anagrafiche;
using Casa.Api.Bollette;
using Casa.Domain;
using Casa.Infrastructure.Movimenti;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Bollette;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.Movimenti;

// 1.1 — la regola di proprietà delle entrate, valutata sul database
public sealed class VisibilitaEntrateTests(DatabaseFixture database) : VisibilitaEntrateTestBase(database)
{
    /// <summary>Id delle entrate di <paramref name="casa"/> visibili a <paramref name="utenteId"/>.</summary>
    private Task<List<int>> VisibiliAsync(CasaDiProva casa, int utenteId) =>
        ConDbAsync(db => db.Movimenti.IgnoreQueryFilters()
            .Where(m => m.AbitazioneId == casa.Client.AbitazioneId)
            .Where(VisibilitaEntrate.Visibile(utenteId))
            .Select(m => m.Id)
            .ToListAsync());

    [Fact]
    public async Task Le_entrate_sono_visibili_secondo_conto_e_titolare()
    {
        var f = await NuovaFamigliaAsync();
        var luca = await AggiungiMembroAsync(f.Mario, "Luca");
        var famiglia = await f.Mario.Client.CreaContoAsync("Conto famiglia", f.Mario.Client.UtenteId, f.Anna.Client.UtenteId);
        var bonificoFamiglia = await f.Mario.Client.CreaModalitaAsync(
            new ModalitaPagamentoRichiesta("Bonifico famiglia", TipoModalita.Conto, ContoId: famiglia.Id));
        var contantiAnna = await f.Mario.Client.CreaModalitaAsync(
            new ModalitaPagamentoRichiesta("Contanti Anna", TipoModalita.Contanti, TitolareUtenteId: f.Anna.Client.UtenteId));

        var personale = await f.Mario.EntrataAsync(2100m, Gennaio10, modalita: f.BonificoMario);
        var comune = await f.Mario.EntrataAsync(150m, Gennaio10, modalita: f.Mario.Conto);
        var cointestata = await f.Mario.EntrataAsync(80m, Gennaio10, modalita: bonificoFamiglia.Id);
        var conTitolare = await f.Anna.EntrataAsync(30m, Gennaio10, modalita: contantiAnna.Id);
        var senzaTitolare = await f.Mario.EntrataAsync(20m, Gennaio10, modalita: f.Mario.Contanti);
        var uscita = await f.Mario.UscitaAsync(45m, Gennaio10, modalita: f.BonificoMario);

        Assert.Equal(
            new[] { personale.Id, comune.Id, cointestata.Id, senzaTitolare.Id, uscita.Id }.Order(),
            (await VisibiliAsync(f.Mario, f.Mario.Client.UtenteId)).Order());
        Assert.Equal(
            new[] { comune.Id, cointestata.Id, conTitolare.Id, senzaTitolare.Id, uscita.Id }.Order(),
            (await VisibiliAsync(f.Mario, f.Anna.Client.UtenteId)).Order());
        Assert.Equal(
            new[] { comune.Id, senzaTitolare.Id, uscita.Id }.Order(),
            (await VisibiliAsync(f.Mario, luca.UtenteId)).Order());
    }

    [Fact]
    public async Task Il_rimborso_di_una_bolletta_e_visibile_a_tutti()
    {
        var f = await NuovaFamigliaAsync();
        var luce = await f.Mario.LuceAsync();
        var conguaglio = await f.Mario.CreaBollettaAsync(BollettaLuce(luce.Id, -20m));
        (await f.Mario.PagaAsync(conguaglio.Id, Gennaio18, f.BonificoMario)).EnsureSuccessStatusCode();
        var rimborso = (await f.Mario.BollettaAsync(conguaglio.Id)).MovimentoId!.Value;

        Assert.Contains(rimborso, await VisibiliAsync(f.Mario, f.Anna.Client.UtenteId));
    }

    [Fact]
    public async Task La_regola_si_traduce_in_una_sola_query()
    {
        var sql = await ConDbAsync(db => Task.FromResult(
            db.Movimenti.IgnoreQueryFilters().Where(VisibilitaEntrate.Visibile(1)).ToQueryString()));

        Assert.Contains("EXISTS", sql);
        // Una sola istruzione: l'unico ";" ammesso separerebbe query distinte.
        Assert.DoesNotContain(";", sql);
    }
}
