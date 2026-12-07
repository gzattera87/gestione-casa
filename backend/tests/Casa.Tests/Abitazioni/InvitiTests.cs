using System.Net;
using System.Net.Http.Json;
using Casa.Api.Abitazioni;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.Abitazioni;

// 4.2 — Invito scaduto/revocato/usato → 410; già membro → nessun duplicato
public sealed class InvitiTests(DatabaseFixture database) : AbitazioniTestBase(database)
{
    [Fact]
    public async Task Generazione_restituisce_link_con_codice_casuale_e_scadenza_a_7_giorni()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var prima = DateTimeOffset.UtcNow;

        var invito = await InvitaAsync(mario, mario.AbitazioneId);
        var altro = await InvitaAsync(mario, mario.AbitazioneId);

        Assert.Matches("^https://casa-test\\.web\\.app/invito/[A-Za-z0-9_-]{22}$", invito.Link);
        Assert.NotEqual(Codice(invito), Codice(altro));
        Assert.InRange(invito.ScadeIl, prima.AddDays(7).AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(7).AddMinutes(1));
        Assert.Equal("Mario", invito.CreatoDaNome);

        var attivi = await mario.Http.GetFromJsonAsync<List<InvitoDto>>(Url(mario.AbitazioneId, "inviti"), ClientAnagrafiche.Json);
        Assert.Equal([altro.Id, invito.Id], attivi!.Select(i => i.Id));
    }

    [Fact]
    public async Task Il_link_usa_l_origine_della_richiesta_se_ammessa()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var richiesta = new HttpRequestMessage(HttpMethod.Post, Url(mario.AbitazioneId, "inviti"))
        {
            Content = JsonContent.Create(new InvitoRichiesta(RuoloAbitazione.Membro), options: ClientAnagrafiche.Json),
        };
        richiesta.Headers.Add("Origin", "https://casa-test.firebaseapp.com");

        var risposta = await mario.Http.SendAsync(richiesta);
        var invito = await risposta.Content.ReadFromJsonAsync<InvitoDto>(ClientAnagrafiche.Json);

        Assert.StartsWith("https://casa-test.firebaseapp.com/invito/", invito!.Link);
    }

    [Fact]
    public async Task Accettazione_crea_il_membro_e_consuma_l_invito()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var anna = await NuovoUtenteAsync("Anna");
        await mario.PutAsync(Url(mario.AbitazioneId), new AbitazioneRichiesta("Casa Milano"));
        var invito = await InvitaAsync(mario, mario.AbitazioneId, RuoloAbitazione.Amministratore);

        var anteprima = await anna.Http.GetFromJsonAsync<AnteprimaInvitoDto>($"/api/v1/inviti/{Codice(invito)}", ClientAnagrafiche.Json);
        Assert.Equal(new AnteprimaInvitoDto(mario.AbitazioneId, "Casa Milano", "Mario", RuoloAbitazione.Amministratore, anteprima!.ScadeIl, false), anteprima);

        var risposta = await AccettaAsync(anna, invito);

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.Equal(mario.AbitazioneId, (await risposta.Content.ReadFromJsonAsync<InvitoAccettatoDto>(ClientAnagrafiche.Json))!.AbitazioneId);
        var me = await MeAsync(anna);
        Assert.Contains(me.Abitazioni, a => a.Id == mario.AbitazioneId && a.Nome == "Casa Milano" && a.Ruolo == "Amministratore");

        var usato = await ConDbAsync(db => db.InvitiAbitazione.IgnoreQueryFilters().SingleAsync(i => i.Id == invito.Id));
        Assert.Equal(anna.UtenteId, usato.UsatoDaUtenteId);
        Assert.NotNull(usato.UsatoIl);
        var attivi = await mario.Http.GetFromJsonAsync<List<InvitoDto>>(Url(mario.AbitazioneId, "inviti"), ClientAnagrafiche.Json);
        Assert.Empty(attivi!);
    }

    [Fact]
    public async Task Invito_gia_usato_risponde_410()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var invito = await InvitaAsync(mario, mario.AbitazioneId);
        await AccettaAsync(await NuovoUtenteAsync("Anna"), invito);
        var luca = await NuovoUtenteAsync("Luca");

        Assert.Equal(HttpStatusCode.Gone, (await luca.Http.GetAsync($"/api/v1/inviti/{Codice(invito)}")).StatusCode);
        Assert.Equal(HttpStatusCode.Gone, (await AccettaAsync(luca, invito)).StatusCode);
        Assert.DoesNotContain((await MeAsync(luca)).Abitazioni, a => a.Id == mario.AbitazioneId);
    }

    [Fact]
    public async Task Invito_revocato_risponde_410()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var anna = await NuovoUtenteAsync("Anna");
        var invito = await InvitaAsync(mario, mario.AbitazioneId);

        var revoca = await mario.Http.DeleteAsync(Url(mario.AbitazioneId, $"inviti/{invito.Id}"));

        Assert.Equal(HttpStatusCode.NoContent, revoca.StatusCode);
        Assert.Equal(HttpStatusCode.Gone, (await AccettaAsync(anna, invito)).StatusCode);
        var problema = await (await anna.Http.GetAsync($"/api/v1/inviti/{Codice(invito)}")).Content.ReadAsStringAsync();
        Assert.Contains("Invito non più valido", problema);
    }

    [Fact]
    public async Task Invito_scaduto_risponde_410()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var anna = await NuovoUtenteAsync("Anna");
        var invito = await InvitaAsync(mario, mario.AbitazioneId);
        await AggiornaInvitoAsync(invito, DateTimeOffset.UtcNow.AddMinutes(-1));

        Assert.Equal(HttpStatusCode.Gone, (await AccettaAsync(anna, invito)).StatusCode);
    }

    [Fact]
    public async Task Codice_inesistente_risponde_410()
    {
        var anna = await NuovoUtenteAsync("Anna");

        var risposta = await anna.Http.PostAsync("/api/v1/inviti/codice-inventato/accetta", null);

        Assert.Equal(HttpStatusCode.Gone, risposta.StatusCode);
    }

    [Fact]
    public async Task Gia_membro_non_crea_duplicati_e_l_invito_resta_utilizzabile()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var anna = await NuovoUtenteAsync("Anna");
        await EntraAsync(mario, mario.AbitazioneId, anna);
        var invito = await InvitaAsync(mario, mario.AbitazioneId, RuoloAbitazione.Amministratore);

        var anteprima = await anna.Http.GetFromJsonAsync<AnteprimaInvitoDto>($"/api/v1/inviti/{Codice(invito)}", ClientAnagrafiche.Json);
        var risposta = await AccettaAsync(anna, invito);

        Assert.True(anteprima!.GiaMembro);
        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var membri = await MembriAsync(mario, mario.AbitazioneId);
        Assert.Equal(2, membri.Count);
        Assert.Equal(RuoloAbitazione.Membro, membri.Single(m => m.UtenteId == anna.UtenteId).Ruolo);

        // L'invito non è stato consumato: Luca può ancora usarlo.
        var luca = await NuovoUtenteAsync("Luca");
        Assert.Equal(HttpStatusCode.OK, (await AccettaAsync(luca, invito)).StatusCode);
    }

    [Fact]
    public async Task Accettazioni_concorrenti_consumano_l_invito_una_sola_volta()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var invito = await InvitaAsync(mario, mario.AbitazioneId);
        var ospiti = await Task.WhenAll(Enumerable.Range(1, 5).Select(i => NuovoUtenteAsync($"Ospite {i}")));

        var risposte = await Task.WhenAll(ospiti.Select(o => AccettaAsync(o, invito)));

        Assert.Single(risposte, r => r.StatusCode == HttpStatusCode.OK);
        Assert.All(risposte.Where(r => r.StatusCode != HttpStatusCode.OK), r => Assert.Equal(HttpStatusCode.Gone, r.StatusCode));
        Assert.Equal(2, (await MembriAsync(mario, mario.AbitazioneId)).Count);
    }

    [Fact]
    public async Task Troppi_tentativi_sui_codici_ricevono_429()
    {
        var anna = await NuovoUtenteAsync("Anna");

        var stati = new List<HttpStatusCode>();
        for (var i = 0; i < 25; i++)
        {
            stati.Add((await anna.Http.GetAsync($"/api/v1/inviti/tentativo{i}")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Gone, stati[0]);
        Assert.Equal(HttpStatusCode.TooManyRequests, stati[^1]);
    }
}
