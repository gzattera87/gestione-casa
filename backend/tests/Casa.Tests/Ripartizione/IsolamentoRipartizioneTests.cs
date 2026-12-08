using System.Net;
using System.Net.Http.Json;
using Casa.Api.Movimenti;
using Casa.Api.Ripartizione;
using Casa.Domain;
using Casa.Infrastructure.Ripartizione;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;

namespace Casa.Tests.Ripartizione;

// 4.3 — La ripartizione riguarda solo l'abitazione della rotta
public sealed class IsolamentoRipartizioneTests(DatabaseFixture database) : RipartizioneTestBase(database)
{
    [Fact]
    public async Task Utente_non_membro()
    {
        var (mario, _) = await MarioEAnnaAsync();
        var casa = mario.AbitazioneId;
        await AttivaAsync(mario, casa);
        var estraneo = await NuovoUtenteAsync("Luca");

        string[] letture = ["", "saldi", $"dettaglio?utenteId={mario.UtenteId}&anno=2027&mese=1", "regolamenti"];
        foreach (var risorsa in letture)
        {
            var risposta = await estraneo.Http.GetAsync(Ripartizione(casa, risorsa));
            Assert.True(risposta.StatusCode == HttpStatusCode.NotFound, $"GET {risorsa}: {risposta.StatusCode}");
        }

        var modifica = await ImpostaAsync(estraneo, casa, false, null);
        var regolamento = await RegolaAsync(estraneo, casa, new RegolamentoRichiesta(estraneo.UtenteId, mario.UtenteId, 10m, Gennaio1));
        Assert.Equal(HttpStatusCode.NotFound, modifica.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, regolamento.StatusCode);
    }

    [Fact]
    public async Task Regolamento_di_un_altra_abitazione_non_si_tocca()
    {
        var (mario, anna) = await MarioEAnnaAsync();
        var risposta = await RegolaAsync(mario, mario.AbitazioneId, new RegolamentoRichiesta(anna.UtenteId, mario.UtenteId, 10m, Gennaio1));
        var id = (await risposta.Content.ReadFromJsonAsync<RegolamentoDto>(ClientAnagrafiche.Json))!.Id;

        // Anna, dalla sua casa, prova a raggiungere il regolamento di Casa Milano.
        var url = Ripartizione(anna.AbitazioneId, $"regolamenti/{id}");
        Assert.Equal(HttpStatusCode.NotFound, (await anna.PutAsync(url, new RegolamentoRichiesta(anna.UtenteId, mario.UtenteId, 1m, Gennaio1))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anna.Http.DeleteAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Quota_per_un_membro_di_un_altra_abitazione()
    {
        // Casa Milano: Mario e Anna. Casa al mare (di Anna): Anna e Luca.
        var (mario, anna) = await MarioEAnnaAsync();
        var milano = mario.AbitazioneId;
        var luca = await NuovoUtenteAsync("Luca");
        await EntraAsync(anna, anna.AbitazioneId, luca);
        await AttivaAsync(mario, milano);
        var casaMilano = await CaricaAsync(mario);

        var risposta = await casaMilano.PostAsync(new MovimentoRichiesta(
            TipoMovimento.Uscita, new DateOnly(2027, 1, 10), 80m, casaMilano.Categoria("Spesa alimentare"), casaMilano.Contanti,
            PagatoDa: new PagatoDaRichiesta(mario.UtenteId),
            Divisione: DivisioneSpesa.Personalizzata,
            Quote: [new QuotaRichiesta(mario.UtenteId, 50m), new QuotaRichiesta(luca.UtenteId, 30m)]));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        Assert.Empty((await casaMilano.MeseAsync(2027, 1)).Movimenti);

        // Anche un regolamento con Luca è rifiutato a Casa Milano.
        var regolamento = await RegolaAsync(mario, milano, new RegolamentoRichiesta(luca.UtenteId, mario.UtenteId, 10m, Gennaio1));
        Assert.Equal(HttpStatusCode.BadRequest, regolamento.StatusCode);
    }

    [Fact]
    public async Task Saldi_separati()
    {
        // Mario e Anna sono membri di Casa Milano (di Mario) e di Casa al mare (di Anna).
        var (mario, anna) = await MarioEAnnaAsync();
        var milano = mario.AbitazioneId;
        var mare = anna.AbitazioneId;
        await EntraAsync(anna, mare, mario);
        await AttivaAsync(mario, milano);
        await AttivaAsync(anna, mare);

        await SpesaAsync(mario, milano, 100m, await CartaAsync(mario, milano, mario));
        await SpesaAsync(anna, mare, 300m, await CartaAsync(anna, mare, anna));
        var regolamento = await RegolaAsync(mario, mare, new RegolamentoRichiesta(mario.UtenteId, anna.UtenteId, 20m, Gennaio1));
        Assert.Equal(HttpStatusCode.Created, regolamento.StatusCode);

        var saldiMilano = await SaldiAsync(anna, milano);
        var saldiMare = await SaldiAsync(mario, mare);

        Assert.Equal(50m, saldiMilano.Membri.Single(m => m.UtenteId == mario.UtenteId).Saldo);
        Assert.Equal(0m, saldiMilano.Membri.Sum(m => m.RegolatoDato));
        Assert.Equal(130m, saldiMare.Membri.Single(m => m.UtenteId == anna.UtenteId).Saldo);
        SommaZero(saldiMilano);
        SommaZero(saldiMare);
    }
}
