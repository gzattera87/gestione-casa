using System.Net;
using System.Net.Http.Json;
using Casa.Api.Ripartizione;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;

namespace Casa.Tests.Ripartizione;

// 4.1 / 4.2 — Saldi, trasferimenti suggeriti, dettaglio e regolamenti
public sealed class SaldiRegolamentiTests(DatabaseFixture database) : RipartizioneTestBase(database)
{
    private static readonly DateOnly Gennaio31 = new(2027, 1, 31);
    private static readonly DateOnly Febbraio5 = new(2027, 2, 5);

    /// <summary>Gennaio: Mario paga 600 € e Anna 360 €, divisi 50/50.</summary>
    private async Task<(ClientAnagrafiche Mario, ClientAnagrafiche Anna, int Casa, int CartaAnna)> GennaioAsync()
    {
        var (mario, anna) = await MarioEAnnaAsync();
        var casa = mario.AbitazioneId;
        await AttivaAsync(mario, casa);
        var cartaMario = await CartaAsync(mario, casa, mario);
        var cartaAnna = await CartaAsync(mario, casa, anna);

        await SpesaAsync(mario, casa, 400m, cartaMario);
        await SpesaAsync(mario, casa, 200m, cartaMario, new DateOnly(2027, 1, 20));
        await SpesaAsync(anna, casa, 360m, cartaAnna);
        return (mario, anna, casa, cartaAnna);
    }

    private static SaldoMembroDto Di(SaldiRipartizioneDto saldi, ClientAnagrafiche utente) =>
        saldi.Membri.Single(m => m.UtenteId == utente.UtenteId);

    [Fact]
    public async Task Due_membri()
    {
        var (mario, anna, casa, _) = await GennaioAsync();

        var saldi = await SaldiAsync(anna, casa);

        var saldoMario = Di(saldi, mario);
        Assert.Equal((600m, 480m, 120m), (saldoMario.Pagato, saldoMario.Dovuto, saldoMario.Saldo));
        var saldoAnna = Di(saldi, anna);
        Assert.Equal((360m, 480m, -120m), (saldoAnna.Pagato, saldoAnna.Dovuto, saldoAnna.Saldo));
        SommaZero(saldi);

        var trasferimento = Assert.Single(saldi.Trasferimenti);
        Assert.Equal(("Anna", "Mario", 120m), (trasferimento.DaNome, trasferimento.ANome, trasferimento.Importo));
    }

    [Fact]
    public async Task Senza_spese_i_membri_hanno_saldo_zero_e_nessun_trasferimento()
    {
        var (mario, _) = await MarioEAnnaAsync();

        var saldi = await SaldiAsync(mario, mario.AbitazioneId);

        Assert.Equal([0m, 0m], saldi.Membri.Select(m => m.Saldo));
        Assert.Empty(saldi.Trasferimenti);
    }

    [Fact]
    public async Task Saldi_a_una_data()
    {
        var (mario, anna, casa, cartaAnna) = await GennaioAsync();
        await SpesaAsync(anna, casa, 1000m, cartaAnna, Febbraio5);
        Assert.Equal(HttpStatusCode.Created,
            (await RegolaAsync(anna, casa, new RegolamentoRichiesta(anna.UtenteId, mario.UtenteId, 50m, Febbraio5))).StatusCode);

        var gennaio = await SaldiAsync(mario, casa, $"?al={Gennaio31:yyyy-MM-dd}");
        var oggi = await SaldiAsync(mario, casa);

        Assert.Equal(Gennaio31, gennaio.Al);
        Assert.Equal(120m, Di(gennaio, mario).Saldo);
        Assert.Equal(0m, Di(gennaio, anna).RegolatoDato);
        // Febbraio: Anna paga 1000 (500 a testa) e dà 50 a Mario → 120 − 500 − 50 = −430 per Mario.
        Assert.Equal(-430m, Di(oggi, mario).Saldo);
        SommaZero(gennaio);
        SommaZero(oggi);
    }

    [Fact]
    public async Task Ex_membro_con_saldo_aperto()
    {
        var (mario, anna) = await MarioEAnnaAsync();
        var casa = mario.AbitazioneId;
        var luca = await NuovoUtenteAsync("Luca");
        await EntraAsync(mario, casa, luca);
        await AttivaAsync(mario, casa);
        await SpesaAsync(mario, casa, 180m, await CartaAsync(mario, casa, mario));

        var rimozione = await mario.Http.DeleteAsync(Url(casa, $"membri/{await MembroIdAsync(mario, casa, luca)}"));
        Assert.Equal(HttpStatusCode.NoContent, rimozione.StatusCode);

        var conLuca = await SaldiAsync(anna, casa);
        var saldoLuca = Di(conLuca, luca);
        Assert.True(saldoLuca.ExMembro);
        Assert.Equal(-60m, saldoLuca.Saldo);
        SommaZero(conLuca);
        Assert.Contains(conLuca.Trasferimenti, t => t.DaUtenteId == luca.UtenteId && t.AUtenteId == mario.UtenteId && t.Importo == 60m);

        // Regolamento verso un ex membro ammesso: chiude il suo saldo e Luca sparisce.
        var regolamento = await RegolaAsync(mario, casa, new RegolamentoRichiesta(luca.UtenteId, mario.UtenteId, 60m, Febbraio5));
        Assert.Equal(HttpStatusCode.Created, regolamento.StatusCode);

        var senzaLuca = await SaldiAsync(anna, casa);
        Assert.DoesNotContain(senzaLuca.Membri, m => m.UtenteId == luca.UtenteId);
        SommaZero(senzaLuca);
    }

    [Fact]
    public async Task Tre_membri_somma_zero_con_resti()
    {
        var (mario, anna) = await MarioEAnnaAsync();
        var casa = mario.AbitazioneId;
        var luca = await NuovoUtenteAsync("Luca");
        await EntraAsync(mario, casa, luca);
        await AttivaAsync(mario, casa);

        await SpesaAsync(mario, casa, 100m, await CartaAsync(mario, casa, mario));
        await SpesaAsync(luca, casa, 10.01m, await CartaAsync(mario, casa, luca));

        var saldi = await SaldiAsync(mario, casa);

        SommaZero(saldi);
        Assert.True(saldi.Trasferimenti.Count <= 2);
        Assert.All(saldi.Trasferimenti, t => Assert.Equal(mario.UtenteId, t.AUtenteId));
    }

    [Fact]
    public async Task Dettaglio_per_membro()
    {
        var (mario, anna, casa, _) = await GennaioAsync();

        var dettaglio = (await anna.Http.GetFromJsonAsync<DettaglioRipartizioneDto>(
            Ripartizione(casa, $"dettaglio?utenteId={anna.UtenteId}&anno=2027&mese=1"), ClientAnagrafiche.Json))!;

        Assert.Equal("Anna", dettaglio.Nome);
        Assert.Equal(3, dettaglio.Uscite.Count);
        Assert.Equal(360m, dettaglio.Pagato);
        Assert.Equal(480m, dettaglio.Dovuto);
        Assert.Equal(["Mario", "Anna", "Mario"], dettaglio.Uscite.Select(u => u.PagatoDaNome));

        var febbraio = (await anna.Http.GetFromJsonAsync<DettaglioRipartizioneDto>(
            Ripartizione(casa, $"dettaglio?utenteId={anna.UtenteId}&anno=2027&mese=2"), ClientAnagrafiche.Json))!;
        Assert.Empty(febbraio.Uscite);
    }

    [Fact]
    public async Task Dettaglio_di_chi_non_e_mai_stato_membro_e_404()
    {
        var (mario, _, casa, _) = await GennaioAsync();
        var estraneo = await NuovoUtenteAsync("Luca");

        var risposta = await mario.Http.GetAsync(Ripartizione(casa, $"dettaglio?utenteId={estraneo.UtenteId}&anno=2027&mese=1"));

        Assert.Equal(HttpStatusCode.NotFound, risposta.StatusCode);
    }

    [Fact]
    public async Task Pareggio()
    {
        var (mario, anna, casa, _) = await GennaioAsync();
        var casaMario = await CaricaAsync(mario);
        var totaliPrima = await casaMario.MeseAsync(2027, 1);

        var risposta = await RegolaAsync(anna, casa, new RegolamentoRichiesta(anna.UtenteId, mario.UtenteId, 120m, Gennaio31, "Bonifico"));
        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        var regolamento = (await risposta.Content.ReadFromJsonAsync<RegolamentoDto>(ClientAnagrafiche.Json))!;
        Assert.Equal(("Anna", "Mario", 120m, "Bonifico", "Anna"),
            (regolamento.DaNome, regolamento.ANome, regolamento.Importo, regolamento.Nota, regolamento.CreatoDaNome));

        var saldi = await SaldiAsync(mario, casa);
        Assert.All(saldi.Membri, m => Assert.Equal(0m, m.Saldo));
        Assert.Equal(120m, Di(saldi, anna).RegolatoDato);
        Assert.Equal(120m, Di(saldi, mario).RegolatoRicevuto);
        Assert.Empty(saldi.Trasferimenti);

        // Non è un movimento: totali ed elenco del mese invariati.
        var totaliDopo = await casaMario.MeseAsync(2027, 1);
        Assert.Equal(totaliPrima.TotaleUscite, totaliDopo.TotaleUscite);
        Assert.Equal(totaliPrima.TotaleEntrate, totaliDopo.TotaleEntrate);
        Assert.Equal(totaliPrima.Movimenti.Count, totaliDopo.Movimenti.Count);
    }

    [Fact]
    public async Task Stessa_persona()
    {
        var (mario, _, casa, _) = await GennaioAsync();

        var risposta = await RegolaAsync(mario, casa, new RegolamentoRichiesta(mario.UtenteId, mario.UtenteId, 10m, Gennaio31));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task Importo_non_positivo_e_rifiutato(int importo)
    {
        var (mario, anna, casa, _) = await GennaioAsync();

        var risposta = await RegolaAsync(mario, casa, new RegolamentoRichiesta(anna.UtenteId, mario.UtenteId, importo, Gennaio31));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Regolamento_verso_chi_non_e_mai_stato_membro_e_rifiutato()
    {
        var (mario, _, casa, _) = await GennaioAsync();
        var estraneo = await NuovoUtenteAsync("Luca");

        var risposta = await RegolaAsync(mario, casa, new RegolamentoRichiesta(mario.UtenteId, estraneo.UtenteId, 10m, Gennaio31));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Modifica_elenco_ed_eliminazione()
    {
        var (mario, anna, casa, _) = await GennaioAsync();
        var creato = (await (await RegolaAsync(anna, casa, new RegolamentoRichiesta(anna.UtenteId, mario.UtenteId, 100m, Gennaio31)))
            .Content.ReadFromJsonAsync<RegolamentoDto>(ClientAnagrafiche.Json))!;
        var url = Ripartizione(casa, $"regolamenti/{creato.Id}");

        // Un altro membro lo corregge.
        var modifica = await mario.PutAsync(url, new RegolamentoRichiesta(anna.UtenteId, mario.UtenteId, 120m, Gennaio31, "  "));
        Assert.Equal(HttpStatusCode.OK, modifica.StatusCode);
        var modificato = (await modifica.Content.ReadFromJsonAsync<RegolamentoDto>(ClientAnagrafiche.Json))!;
        Assert.Equal(120m, modificato.Importo);
        Assert.Null(modificato.Nota);
        Assert.Equal(anna.UtenteId, modificato.CreatoDaUtenteId);

        var elenco = await mario.Http.GetFromJsonAsync<List<RegolamentoDto>>(Ripartizione(casa, "regolamenti"), ClientAnagrafiche.Json);
        Assert.Equal([creato.Id], elenco!.Select(r => r.Id));

        Assert.Equal(HttpStatusCode.NoContent, (await anna.Http.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anna.Http.DeleteAsync(url)).StatusCode);
        Assert.Equal(120m, Di(await SaldiAsync(mario, casa), mario).Saldo);
    }
}
