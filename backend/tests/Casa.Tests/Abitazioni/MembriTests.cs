using System.Net;
using Casa.Api.Abitazioni;
using Casa.Domain;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.Abitazioni;

// 4.3 — Ultimo Amministratore non può uscire né declassarsi (409)
// 4.4 — Membro rimosso → 404 sulle rotte dell'abitazione
public sealed class MembriTests(DatabaseFixture database) : AbitazioniTestBase(database)
{
    [Fact]
    public async Task L_unico_Amministratore_non_puo_uscire_se_ci_sono_altri_membri()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var anna = await NuovoUtenteAsync("Anna");
        await EntraAsync(mario, mario.AbitazioneId, anna);

        var esci = await mario.Http.DeleteAsync(Url(mario.AbitazioneId, "membri/me"));
        var rimuoviSe = await mario.Http.DeleteAsync(Url(mario.AbitazioneId, $"membri/{await MembroIdAsync(mario, mario.AbitazioneId, mario)}"));

        Assert.Equal(HttpStatusCode.Conflict, esci.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, rimuoviSe.StatusCode);
        Assert.Contains("almeno un Amministratore", await esci.Content.ReadAsStringAsync());
        Assert.Equal(2, (await MembriAsync(mario, mario.AbitazioneId)).Count);
    }

    [Fact]
    public async Task L_unico_Amministratore_non_puo_declassarsi()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var casa = mario.AbitazioneId;

        var risposta = await mario.PutAsync(
            Url(casa, $"membri/{await MembroIdAsync(mario, casa, mario)}"), new RuoloRichiesta(RuoloAbitazione.Membro));

        Assert.Equal(HttpStatusCode.Conflict, risposta.StatusCode);
        Assert.Equal(RuoloAbitazione.Amministratore, (await MembriAsync(mario, casa)).Single().Ruolo);
    }

    [Fact]
    public async Task Dopo_aver_nominato_un_altro_Amministratore_si_puo_uscire()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var anna = await NuovoUtenteAsync("Anna");
        var casa = mario.AbitazioneId;
        await EntraAsync(mario, casa, anna, RuoloAbitazione.Amministratore);

        var declassa = await mario.PutAsync(
            Url(casa, $"membri/{await MembroIdAsync(mario, casa, mario)}"), new RuoloRichiesta(RuoloAbitazione.Membro));
        var esci = await mario.Http.DeleteAsync(Url(casa, "membri/me"));

        Assert.Equal(HttpStatusCode.NoContent, declassa.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, esci.StatusCode);
        Assert.DoesNotContain((await MeAsync(mario)).Abitazioni, a => a.Id == casa);
        var rimasti = await MembriAsync(anna, casa);
        Assert.Equal(anna.UtenteId, Assert.Single(rimasti).UtenteId);
    }

    [Fact]
    public async Task Due_Amministratori_che_escono_insieme_lasciano_almeno_un_Amministratore()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var anna = await NuovoUtenteAsync("Anna");
        var luca = await NuovoUtenteAsync("Luca");
        var casa = mario.AbitazioneId;
        await EntraAsync(mario, casa, anna, RuoloAbitazione.Amministratore);
        await EntraAsync(mario, casa, luca);

        var risposte = await Task.WhenAll(
            mario.Http.DeleteAsync(Url(casa, "membri/me")),
            anna.Http.DeleteAsync(Url(casa, "membri/me")));

        Assert.Single(risposte, r => r.StatusCode == HttpStatusCode.NoContent);
        Assert.Single(risposte, r => r.StatusCode == HttpStatusCode.Conflict);
        var amministratori = await ConDbAsync(db => db.MembriAbitazione
            .CountAsync(m => m.AbitazioneId == casa && m.Ruolo == RuoloAbitazione.Amministratore));
        Assert.Equal(1, amministratori);
    }

    [Fact]
    public async Task Un_Membro_puo_uscire()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var anna = await NuovoUtenteAsync("Anna");
        await EntraAsync(mario, mario.AbitazioneId, anna);

        var risposta = await anna.Http.DeleteAsync(Url(mario.AbitazioneId, "membri/me"));

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.Equal(["Casa mia"], (await MeAsync(anna)).Abitazioni.Select(a => a.Nome));
        Assert.Equal(anna.AbitazioneId, Assert.Single((await MeAsync(anna)).Abitazioni).Id);
    }

    [Fact]
    public async Task Se_esce_l_unico_membro_l_abitazione_viene_eliminata()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var casa = mario.AbitazioneId;

        var risposta = await mario.Http.DeleteAsync(Url(casa, "membri/me"));

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.Empty((await MeAsync(mario)).Abitazioni);
        Assert.False(await ConDbAsync(db => db.Abitazioni.AnyAsync(a => a.Id == casa)));
    }

    [Fact]
    public async Task Membro_rimosso_riceve_404_e_i_suoi_movimenti_restano()
    {
        var mario = await NuovaCasaAsync("Mario");
        var anna = await NuovoUtenteAsync("Anna");
        var casa = mario.Client.AbitazioneId;
        await EntraAsync(mario.Client, casa, anna);

        // Anna registra una spesa e passa dal filtro: la sua appartenenza è in cache.
        var spesa = await anna.PostAsync(mario.Movimenti, new Api.Movimenti.MovimentoRichiesta(
            TipoMovimento.Uscita, Gennaio10, 25m, mario.Categoria("Spesa alimentare"), mario.Conto));
        Assert.Equal(HttpStatusCode.Created, spesa.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anna.Http.GetAsync(Url(casa, "prova"))).StatusCode);

        var rimozione = await mario.Client.Http.DeleteAsync(Url(casa, $"membri/{await MembroIdAsync(mario.Client, casa, anna)}"));

        Assert.Equal(HttpStatusCode.NoContent, rimozione.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anna.Http.GetAsync(Url(casa, "prova"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anna.Http.GetAsync(mario.Movimenti + "?anno=2027&mese=1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anna.Http.GetAsync(Url(casa, "membri"))).StatusCode);

        var movimenti = await mario.MeseAsync(2027, 1);
        Assert.Equal("Anna", Assert.Single(movimenti.Movimenti).CreatoDaNome);
    }

    [Fact]
    public async Task Membro_inesistente_risponde_404()
    {
        var mario = await NuovoUtenteAsync("Mario");

        var risposta = await mario.Http.DeleteAsync(Url(mario.AbitazioneId, "membri/999999"));

        Assert.Equal(HttpStatusCode.NotFound, risposta.StatusCode);
    }
}
