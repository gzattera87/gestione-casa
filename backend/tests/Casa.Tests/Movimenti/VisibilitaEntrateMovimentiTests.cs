using System.Net;
using System.Net.Http.Json;
using Casa.Api.Anagrafiche;
using Casa.Api.Movimenti;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Microsoft.AspNetCore.Mvc;

namespace Casa.Tests.Movimenti;

// 2.1–2.4 — le entrate di altri nella scheda Movimenti
public sealed class VisibilitaEntrateMovimentiTests(DatabaseFixture database) : VisibilitaEntrateTestBase(database)
{
    private static MovimentoRichiesta Entrata(CasaDiProva casa, decimal importo, int modalita) =>
        new(TipoMovimento.Entrata, Gennaio10, importo, casa.Categoria("Stipendio"), modalita);

    private static MovimentoRichiesta Uscita(CasaDiProva casa, decimal importo, int modalita) =>
        new(TipoMovimento.Uscita, Gennaio10, importo, casa.Categoria("Spesa alimentare"), modalita);

    private static async Task Rifiutata_sulla_modalita(HttpResponseMessage risposta)
    {
        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        var problema = await risposta.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal("modalitaPagamentoId", Assert.Single(problema!.Errors).Key);
    }

    [Fact]
    public async Task Le_entrate_di_altri_sono_escluse_da_elenco_e_totali()
    {
        var f = await NuovaFamigliaAsync();
        var stipendio = await f.Mario.EntrataAsync(2100m, Gennaio10, modalita: f.BonificoMario);
        var condivisa = await f.Mario.EntrataAsync(150m, Gennaio10);
        var uscita = await f.Mario.UscitaAsync(300m, Gennaio10);

        var anna = await f.Anna.MeseAsync(2027, 1);
        var mario = await f.Mario.MeseAsync(2027, 1);

        Assert.Equal(new[] { condivisa.Id, uscita.Id }.Order(), anna.Movimenti.Select(m => m.Id).Order());
        Assert.Equal((150m, 300m, -150m), (anna.TotaleEntrate, anna.TotaleUscite, anna.Saldo));
        Assert.Contains(stipendio.Id, mario.Movimenti.Select(m => m.Id));
        Assert.Equal(2250m, mario.TotaleEntrate);
    }

    [Fact]
    public async Task Il_filtro_per_membro_non_mostra_le_sue_entrate_personali()
    {
        var f = await NuovaFamigliaAsync();
        await f.Mario.EntrataAsync(2100m, Gennaio10, modalita: f.BonificoMario);
        var condivisa = await f.Mario.EntrataAsync(150m, Gennaio10);
        var uscita = await f.Mario.UscitaAsync(300m, Gennaio10, modalita: f.BancomatMario);

        var mese = await f.Anna.MeseAsync(2027, 1, $"&creatoDa={f.Mario.Client.UtenteId}");

        Assert.Equal(new[] { condivisa.Id, uscita.Id }.Order(), mese.Movimenti.Select(m => m.Id).Order());
        Assert.Equal(150m, mese.TotaleEntrate);
    }

    [Fact]
    public async Task Dettaglio_modifica_ed_eliminazione_di_un_entrata_di_altri_rispondono_404()
    {
        var f = await NuovaFamigliaAsync();
        var stipendio = await f.Mario.EntrataAsync(2100m, Gennaio10, modalita: f.BonificoMario);
        var url = $"{f.Anna.Movimenti}/{stipendio.Id}";

        var dettaglio = await f.Anna.Client.Http.GetAsync(url);
        var modifica = await f.Anna.Client.PutAsync(url, Entrata(f.Anna, 1m, f.Anna.Conto));
        var eliminazione = await f.Anna.Client.Http.DeleteAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, dettaglio.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, modifica.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, eliminazione.StatusCode);
        var rimasto = Assert.Single((await f.Mario.MeseAsync(2027, 1)).Movimenti);
        Assert.Equal((2100m, f.BonificoMario), (rimasto.Importo, rimasto.ModalitaPagamentoId));
    }

    [Fact]
    public async Task L_uscita_di_un_altro_membro_resta_modificabile_ed_eliminabile()
    {
        var f = await NuovaFamigliaAsync();
        var uscita = await f.Mario.UscitaAsync(45.30m, Gennaio10, modalita: f.BancomatMario);
        var url = $"{f.Anna.Movimenti}/{uscita.Id}";

        var modifica = await f.Anna.Client.PutAsync(url, Uscita(f.Anna, 47.30m, f.BancomatMario));
        var eliminazione = await f.Anna.Client.Http.DeleteAsync(url);

        Assert.Equal(HttpStatusCode.OK, modifica.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, eliminazione.StatusCode);
    }

    [Fact]
    public async Task Un_entrata_su_una_modalita_di_altri_non_si_registra()
    {
        var f = await NuovaFamigliaAsync();

        await Rifiutata_sulla_modalita(await f.Anna.PostAsync(Entrata(f.Anna, 100m, f.BonificoMario)));

        Assert.Empty((await f.Mario.MeseAsync(2027, 1)).Movimenti);
        Assert.Equal(HttpStatusCode.Created, (await f.Mario.PostAsync(Entrata(f.Mario, 100m, f.BonificoMario))).StatusCode);
    }

    [Fact]
    public async Task Un_uscita_non_diventa_un_entrata_di_altri()
    {
        var f = await NuovaFamigliaAsync();
        var uscita = await f.Mario.UscitaAsync(45m, Gennaio10, modalita: f.BancomatMario);

        var risposta = await f.Anna.Client.PutAsync($"{f.Anna.Movimenti}/{uscita.Id}", Entrata(f.Anna, 45m, f.BancomatMario));

        await Rifiutata_sulla_modalita(risposta);
        Assert.Equal(TipoMovimento.Uscita, Assert.Single((await f.Anna.MeseAsync(2027, 1)).Movimenti).Tipo);
    }

    [Fact]
    public async Task La_modalita_di_un_altra_abitazione_resta_rifiutata()
    {
        var f = await NuovaFamigliaAsync();
        var mare = await NuovaCasaAsync("Mario al mare");

        await Rifiutata_sulla_modalita(await f.Mario.PostAsync(Entrata(f.Mario, 100m, mare.Conto)));

        Assert.Empty((await f.Mario.MeseAsync(2027, 1)).Movimenti);
    }

    [Fact]
    public async Task La_proprieta_segue_lo_stato_attuale_di_conto_e_intestatari()
    {
        var f = await NuovaFamigliaAsync();
        var stipendio = await f.Mario.EntrataAsync(2100m, Gennaio10, modalita: f.BonificoMario);
        var condivisa = await f.Mario.EntrataAsync(150m, Gennaio10);
        async Task<IEnumerable<int>> VisteDaAnnaAsync() => (await f.Anna.MeseAsync(2027, 1)).Movimenti.Select(m => m.Id).Order();

        // Anna diventa cointestataria di "Conto Mario".
        (await f.Mario.Client.PutAsync($"{f.Mario.Client.Conti}/{f.ContoMario}",
            new ContoRichiesta("Conto Mario", IntestatariUtenteIds: [f.Mario.Client.UtenteId, f.Anna.Client.UtenteId])))
            .EnsureSuccessStatusCode();
        Assert.Equal(new[] { stipendio.Id, condivisa.Id }.Order(), await VisteDaAnnaAsync());

        // La modalità del conto comune viene spostata su un conto solo di Mario.
        var soloMario = await f.Mario.Client.CreaContoAsync("Risparmi Mario", f.Mario.Client.UtenteId);
        var conto = f.Mario.Modalita.Single(m => m.Id == f.Mario.Conto);
        (await f.Mario.Client.PutAsync($"{f.Mario.Client.Modalita}/{conto.Id}",
            new ModalitaPagamentoRichiesta(conto.Nome, conto.Tipo, ContoId: soloMario.Id))).EnsureSuccessStatusCode();
        Assert.Equal(new[] { stipendio.Id }, await VisteDaAnnaAsync());
    }
}
