using System.Net;
using System.Net.Http.Headers;
using Casa.Tests.Infrastruttura;

namespace Casa.Tests;

// 5.1 — 401 senza token, 200 su /health
public sealed class AutenticazioneTests(DatabaseFixture database) : ApiTestBase(database)
{
    [Fact]
    public async Task Health_risponde_200_senza_autenticazione()
    {
        var risposta = await Factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        // Senza App:Ambiente si assume produzione.
        Assert.Contains("\"ambiente\":\"produzione\"", await risposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Api_senza_token_risponde_401_con_ProblemDetails()
    {
        var risposta = await Factory.CreateClient().GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, risposta.StatusCode);
        Assert.Equal("application/problem+json", risposta.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Token_scaduto_risponde_401()
    {
        var token = TokenDiProva.Crea(TokenDiProva.NuovoUid(), scadenza: DateTime.UtcNow.AddHours(-1));

        var risposta = await GetConToken("/api/v1/me", token);

        Assert.Equal(HttpStatusCode.Unauthorized, risposta.StatusCode);
    }

    [Fact]
    public async Task Token_di_un_altro_progetto_risponde_401()
    {
        var token = TokenDiProva.Crea(TokenDiProva.NuovoUid(), audience: "altro-progetto");

        var risposta = await GetConToken("/api/v1/me", token);

        Assert.Equal(HttpStatusCode.Unauthorized, risposta.StatusCode);
    }

    private Task<HttpResponseMessage> GetConToken(string url, string token)
    {
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client.GetAsync(url);
    }
}
