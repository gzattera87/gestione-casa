using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Casa.Api.Notifiche;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;

namespace Casa.Tests.Notifiche;

// promemoria-scadenze — scenario "Notifica di prova" e requisito "Esecuzione pianificata protetta".
public sealed class ProvaEdEsecuzioneProtettaTests(DatabaseFixture database) : PromemoriaTestBase(database)
{
    private HttpRequestMessage Esecuzione(string? token) => new(HttpMethod.Post, NotificheExtensions.RottaEsecuzione)
    {
        Headers = { Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token) },
    };

    private async Task<HttpStatusCode> EseguiConAsync(string? token) =>
        (await Factory.CreateClient().SendAsync(Esecuzione(token))).StatusCode;

    [Fact]
    public async Task Notifica_di_prova_arriva_a_tutti_i_dispositivi_e_rimuove_quelli_non_validi()
    {
        var client = Factory.ClientPer(TokenDiProva.NuovoUid());
        var telefono = await RegistraDispositivoAsync(client);
        var computer = await RegistraDispositivoAsync(client);
        var scaduto = await RegistraDispositivoAsync(client);
        Factory.Notifiche.TokenNonValidi[scaduto] = true;

        var esito = await (await client.PostAsync("/api/v1/me/dispositivi/prova", null))
            .Content.ReadFromJsonAsync<EsitoProvaDto>(ClientAnagrafiche.Json);

        Assert.Equal(new EsitoProvaDto(2, 1), esito);
        Assert.Equal("Le notifiche di Casa funzionano", Assert.Single(Ricevute(telefono)).Messaggio.Testo);
        Assert.Single(Ricevute(computer));
        var elenco = await client.GetFromJsonAsync<List<DispositivoDto>>("/api/v1/me/dispositivi", ClientAnagrafiche.Json);
        Assert.Equal(2, elenco!.Count);
    }

    [Fact]
    public async Task Notifica_di_prova_senza_dispositivi()
    {
        var client = Factory.ClientPer(TokenDiProva.NuovoUid());

        var esito = await (await client.PostAsync("/api/v1/me/dispositivi/prova", null))
            .Content.ReadFromJsonAsync<EsitoProvaDto>(ClientAnagrafiche.Json);

        Assert.Equal(new EsitoProvaDto(0, 0), esito);
    }

    [Fact]
    public async Task Scheduler_con_token_valido_esegue_e_risponde_con_il_riepilogo()
    {
        var anna = await NuovaCasaAsync("Anna Bianchi");
        var token = await RegistraDispositivoAsync(anna.Client.Http);
        await BollettaAsync(anna, "Luce casa", 118.60m, Gennaio20);
        Oggi(Gennaio17);

        var risposta = await Factory.CreateClient().SendAsync(Esecuzione(TokenDiProva.CreaScheduler()));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var riepilogo = await risposta.Content.ReadFromJsonAsync<RiepilogoPromemoria>(ClientAnagrafiche.Json);
        Assert.True(riepilogo!.Abitazioni >= 1);
        Assert.True(riepilogo.Notifiche >= 1);
        Assert.Single(Ricevute(token));
    }

    [Fact]
    public async Task Token_utente_Firebase_risponde_401_e_non_invia_nulla()
    {
        var anna = await NuovaCasaAsync("Anna Bianchi");
        var token = await RegistraDispositivoAsync(anna.Client.Http);
        await BollettaAsync(anna, "Luce casa", 118.60m, Gennaio20);
        Oggi(Gennaio17);

        var stato = await EseguiConAsync(TokenDiProva.Crea(TokenDiProva.NuovoUid()));

        Assert.Equal(HttpStatusCode.Unauthorized, stato);
        Assert.Empty(Ricevute(token));
    }

    [Fact]
    public async Task Senza_token_risponde_401() =>
        Assert.Equal(HttpStatusCode.Unauthorized, await EseguiConAsync(null));

    [Fact]
    public async Task Audience_errata_risponde_401() =>
        Assert.Equal(HttpStatusCode.Unauthorized, await EseguiConAsync(TokenDiProva.CreaScheduler(audience: "https://altro-servizio.a.run.app")));

    [Fact]
    public async Task Email_diversa_risponde_401() =>
        Assert.Equal(HttpStatusCode.Unauthorized, await EseguiConAsync(TokenDiProva.CreaScheduler(email: "altro@casa-test.iam.gserviceaccount.com")));

    [Fact]
    public async Task Email_non_verificata_risponde_401() =>
        Assert.Equal(HttpStatusCode.Unauthorized, await EseguiConAsync(TokenDiProva.CreaScheduler(emailVerificata: false)));

    [Fact]
    public async Task Issuer_diverso_da_Google_risponde_401() =>
        Assert.Equal(HttpStatusCode.Unauthorized, await EseguiConAsync(TokenDiProva.CreaScheduler(issuer: "https://securetoken.google.com/casa-test")));

    [Fact]
    public async Task Token_dello_scheduler_non_vale_per_le_api_utente() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await Factory.CreateClient().SendAsync(new HttpRequestMessage(HttpMethod.Get, "/api/v1/me")
        {
            Headers = { Authorization = new AuthenticationHeaderValue("Bearer", TokenDiProva.CreaScheduler()) },
        })).StatusCode);
}
