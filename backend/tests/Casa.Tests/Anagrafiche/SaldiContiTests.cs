using System.Net;
using Casa.Api.Anagrafiche;
using Casa.Domain;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;

namespace Casa.Tests.Anagrafiche;

// conti — Saldo corrente per conto, Consultazione dei saldi ("Conto senza movimenti").
public sealed class SaldiContiTests(DatabaseFixture database) : MovimentiTestBase(database)
{
    private static readonly DateOnly Gennaio1 = new(2027, 1, 1);

    /// <summary>"Conto BancaX" (1.000 € al 01/01/2027) con "Bonifico", "Bancomat Mario" e "Carta di credito" collegate.</summary>
    private sealed record Scenario(CasaDiProva Casa, ContoDto BancaX, int Bonifico, int Bancomat, int CartaCredito)
    {
        public async Task<decimal> SaldoAsync(int contoId) =>
            (await Casa.SaldiAsync()).Conti.Single(c => c.Id == contoId).Saldo;
    }

    private async Task<Scenario> ScenarioAsync()
    {
        var client = (await NuovaCasaAsync()).Client;
        var bancaX = await client.CreaContoAsync(new ContoRichiesta("Conto BancaX", SaldoIniziale: 1000m, DataSaldoIniziale: Gennaio1));
        var bonifico = await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Bonifico", TipoModalita.Conto, ContoId: bancaX.Id));
        var bancomat = await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Bancomat Mario", TipoModalita.Carta, ContoId: bancaX.Id));
        var carta = await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Carta di credito", TipoModalita.Carta, ContoId: bancaX.Id));
        return new Scenario(await CaricaAsync(client), bancaX, bonifico.Id, bancomat.Id, carta.Id);
    }

    [Fact]
    public async Task Movimenti_di_piu_modalita_sommano_sul_conto()
    {
        var s = await ScenarioAsync();

        await s.Casa.EntrataAsync(2000m, Gennaio10, modalita: s.Bonifico);
        await s.Casa.UscitaAsync(300m, Gennaio10, modalita: s.Bancomat);
        await s.Casa.UscitaAsync(150m, Gennaio10, modalita: s.CartaCredito);

        Assert.Equal(2550m, await s.SaldoAsync(s.BancaX.Id));
    }

    [Fact]
    public async Task Prelievo_verso_modalita_senza_conto_diminuisce_il_saldo()
    {
        var s = await ScenarioAsync();

        await s.Casa.GirocontoAsync(100m, Gennaio10, s.Bancomat, s.Casa.Contanti);

        Assert.Equal(900m, await s.SaldoAsync(s.BancaX.Id));
    }

    [Fact]
    public async Task Giroconto_tra_modalita_dello_stesso_conto_non_cambia_il_saldo()
    {
        var s = await ScenarioAsync();

        await s.Casa.GirocontoAsync(250m, Gennaio10, s.Bonifico, s.Bancomat);

        Assert.Equal(1000m, await s.SaldoAsync(s.BancaX.Id));
    }

    [Fact]
    public async Task Giroconto_tra_conti_sposta_il_saldo()
    {
        var s = await ScenarioAsync();
        var deposito = await s.Casa.Client.CreaContoAsync("Conto deposito");
        var risparmio = await s.Casa.Client.CreaModalitaAsync(
            new ModalitaPagamentoRichiesta("Bonifico risparmio", TipoModalita.Conto, ContoId: deposito.Id));

        await s.Casa.GirocontoAsync(500m, Gennaio10, s.Bonifico, risparmio.Id);

        Assert.Equal(500m, await s.SaldoAsync(s.BancaX.Id));
        Assert.Equal(500m, await s.SaldoAsync(deposito.Id));
    }

    [Fact]
    public async Task Movimenti_precedenti_al_saldo_iniziale_non_incidono()
    {
        var s = await ScenarioAsync();

        await s.Casa.UscitaAsync(999m, new DateOnly(2026, 12, 31), modalita: s.Bancomat);
        await s.Casa.EntrataAsync(10m, Gennaio1, modalita: s.Bonifico);

        Assert.Equal(1010m, await s.SaldoAsync(s.BancaX.Id));
    }

    [Fact]
    public async Task Cambio_di_conto_sposta_anche_i_movimenti_gia_registrati()
    {
        var s = await ScenarioAsync();
        var contoAnna = await s.Casa.Client.CreaContoAsync("Conto Anna");
        await s.Casa.UscitaAsync(150m, Gennaio10, modalita: s.CartaCredito);

        var risposta = await s.Casa.Client.PutAsync($"{s.Casa.Client.Modalita}/{s.CartaCredito}",
            new ModalitaPagamentoRichiesta("Carta di credito", TipoModalita.Carta, ContoId: contoAnna.Id));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.Equal(1000m, await s.SaldoAsync(s.BancaX.Id));
        Assert.Equal(-150m, await s.SaldoAsync(contoAnna.Id));
    }

    [Fact]
    public async Task Modalita_senza_conto_non_cambia_alcun_saldo()
    {
        var s = await ScenarioAsync();
        var prima = await s.Casa.SaldiAsync();

        await s.Casa.UscitaAsync(40m, Gennaio10, modalita: s.Casa.Contanti);

        var dopo = await s.Casa.SaldiAsync();
        Assert.Equal(prima.Conti.Select(c => c.Saldo), dopo.Conti.Select(c => c.Saldo));
        Assert.Equal(prima.Totale, dopo.Totale);
    }

    [Fact]
    public async Task Conto_senza_movimenti_ha_saldo_zero_e_il_totale_somma_i_conti_attivi()
    {
        var s = await ScenarioAsync();
        var vuoto = await s.Casa.Client.CreaContoAsync("Conto vuoto", s.Casa.Client.UtenteId);

        var saldi = await s.Casa.SaldiAsync();

        var voce = saldi.Conti.Single(c => c.Id == vuoto.Id);
        Assert.Equal(0m, voce.Saldo);
        Assert.Equal([s.Casa.Client.UtenteId], voce.Intestatari.Select(i => i.UtenteId));
        Assert.Equal(saldi.Conti.Sum(c => c.Saldo), saldi.Totale);
        Assert.Equal(1000m, saldi.Totale);
    }
}
