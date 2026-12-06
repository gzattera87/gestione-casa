using System.Net;
using System.Net.Http.Json;
using Casa.Tests.Infrastruttura;

namespace Casa.Tests;

// 5.3 — Non membro su rotta di abitazione → 404
public sealed class AbitazioneCorrenteTests(DatabaseFixture database) : ApiTestBase(database)
{
    private sealed record ProvaDto(int AbitazioneId, string Ruolo);

    [Fact]
    public async Task Membro_accede_alla_propria_abitazione()
    {
        var client = Factory.ClientPer(TokenDiProva.NuovoUid());
        var abitazioneId = await PrimaAbitazioneAsync(client);

        var prova = await client.GetFromJsonAsync<ProvaDto>($"/api/v1/abitazioni/{abitazioneId}/prova");

        Assert.Equal(abitazioneId, prova!.AbitazioneId);
        Assert.Equal("Amministratore", prova.Ruolo);
    }

    [Fact]
    public async Task Non_membro_riceve_404()
    {
        var abitazioneDiMario = await PrimaAbitazioneAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));
        var anna = Factory.ClientPer(TokenDiProva.NuovoUid(), nome: "Anna");

        var risposta = await anna.GetAsync($"/api/v1/abitazioni/{abitazioneDiMario}/prova");

        Assert.Equal(HttpStatusCode.NotFound, risposta.StatusCode);
        Assert.Equal("application/problem+json", risposta.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Abitazione_inesistente_riceve_404()
    {
        var client = Factory.ClientPer(TokenDiProva.NuovoUid());

        var risposta = await client.GetAsync($"/api/v1/abitazioni/{int.MaxValue}/prova");

        Assert.Equal(HttpStatusCode.NotFound, risposta.StatusCode);
    }

    private static async Task<int> PrimaAbitazioneAsync(HttpClient client)
    {
        var me = await client.GetFromJsonAsync<MeTests.MeRisposta>("/api/v1/me");
        return me!.Abitazioni[0].Id;
    }
}
