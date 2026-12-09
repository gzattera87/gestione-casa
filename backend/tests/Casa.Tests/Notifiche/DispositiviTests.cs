using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Casa.Api.Notifiche;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;

namespace Casa.Tests.Notifiche;

// promemoria-scadenze — Attivazione delle notifiche sul dispositivo, Disattivazione e logout.
public sealed class DispositiviTests(DatabaseFixture database) : ApiTestBase(database)
{
    private const string Url = "/api/v1/me/dispositivi";

    private static string NuovoToken() => "fcm-" + Guid.NewGuid().ToString("N");

    private static async Task RegistraAsync(HttpClient client, string token, string? descrizione = "Chrome su Android")
    {
        var risposta = await client.PostAsJsonAsync(Url, new DispositivoRichiesta(token, PiattaformaPush.Web, descrizione), ClientAnagrafiche.Json);
        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
    }

    private static async Task<List<DispositivoDto>> ElencoAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<List<DispositivoDto>>(Url, ClientAnagrafiche.Json))!;

    [Fact]
    public async Task Registrazione_aggiunge_il_dispositivo_all_elenco_senza_esporre_il_token()
    {
        var client = Factory.ClientPer(TokenDiProva.NuovoUid());
        var token = NuovoToken();
        await RegistraAsync(client, token);
        await RegistraAsync(client, NuovoToken(), "Safari su iPhone");

        var json = await client.GetStringAsync(Url);

        Assert.DoesNotContain(token, json);
        using var documento = JsonDocument.Parse(json);
        Assert.Equal(2, documento.RootElement.GetArrayLength());
        Assert.All(documento.RootElement.EnumerateArray(), d => Assert.False(d.TryGetProperty("token", out _)));
    }

    [Fact]
    public async Task Registrare_di_nuovo_lo_stesso_token_non_crea_un_doppione()
    {
        var client = Factory.ClientPer(TokenDiProva.NuovoUid());
        var token = NuovoToken();
        await RegistraAsync(client, token, "Prima");
        await RegistraAsync(client, token, "Dopo");

        var elenco = await ElencoAsync(client);

        Assert.Equal("Dopo", Assert.Single(elenco).Descrizione);
    }

    [Fact]
    public async Task Stesso_dispositivo_altro_account_passa_all_ultimo_utente()
    {
        var mario = Factory.ClientPer(TokenDiProva.NuovoUid());
        var anna = Factory.ClientPer(TokenDiProva.NuovoUid(), "Anna Bianchi");
        var token = NuovoToken();
        await RegistraAsync(mario, token);

        await RegistraAsync(anna, token);

        Assert.Empty(await ElencoAsync(mario));
        Assert.Single(await ElencoAsync(anna));
    }

    [Fact]
    public async Task Rimozione_dal_body_elimina_il_dispositivo_ed_e_204_anche_se_non_esiste()
    {
        var client = Factory.ClientPer(TokenDiProva.NuovoUid());
        var token = NuovoToken();
        await RegistraAsync(client, token);

        var prima = await client.PostAsJsonAsync($"{Url}/rimozione", new RimozioneDispositivoRichiesta(token));
        var seconda = await client.PostAsJsonAsync($"{Url}/rimozione", new RimozioneDispositivoRichiesta(token));

        Assert.Equal(HttpStatusCode.NoContent, prima.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, seconda.StatusCode);
        Assert.Empty(await ElencoAsync(client));
    }

    [Fact]
    public async Task Rimozione_dal_body_non_tocca_il_token_di_un_altro_utente()
    {
        var mario = Factory.ClientPer(TokenDiProva.NuovoUid());
        var anna = Factory.ClientPer(TokenDiProva.NuovoUid(), "Anna Bianchi");
        var token = NuovoToken();
        await RegistraAsync(mario, token);

        await anna.PostAsJsonAsync($"{Url}/rimozione", new RimozioneDispositivoRichiesta(token));

        Assert.Single(await ElencoAsync(mario));
    }

    [Fact]
    public async Task Delete_per_id_rimuove_un_proprio_dispositivo()
    {
        var client = Factory.ClientPer(TokenDiProva.NuovoUid());
        await RegistraAsync(client, NuovoToken());
        var id = Assert.Single(await ElencoAsync(client)).Id;

        var risposta = await client.DeleteAsync($"{Url}/{id}");

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.Empty(await ElencoAsync(client));
    }

    [Fact]
    public async Task Dispositivo_di_un_altro_utente_risponde_404()
    {
        var mario = Factory.ClientPer(TokenDiProva.NuovoUid());
        var anna = Factory.ClientPer(TokenDiProva.NuovoUid(), "Anna Bianchi");
        await RegistraAsync(mario, NuovoToken());
        var id = Assert.Single(await ElencoAsync(mario)).Id;

        var risposta = await anna.DeleteAsync($"{Url}/{id}");

        Assert.Equal(HttpStatusCode.NotFound, risposta.StatusCode);
        Assert.Single(await ElencoAsync(mario));
    }

    [Fact]
    public async Task Token_mancante_risponde_400()
    {
        var client = Factory.ClientPer(TokenDiProva.NuovoUid());

        var risposta = await client.PostAsJsonAsync(Url, new { token = "", piattaforma = "Web" });

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Senza_autenticazione_risponde_401()
    {
        var risposta = await Factory.CreateClient().GetAsync(Url);

        Assert.Equal(HttpStatusCode.Unauthorized, risposta.StatusCode);
    }
}
