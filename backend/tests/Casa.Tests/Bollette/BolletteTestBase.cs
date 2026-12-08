using System.Net.Http.Json;
using Casa.Api.Bollette;
using Casa.Api.Utenze;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;

namespace Casa.Tests.Bollette;

/// <summary>Casa di prova con le API di utenze e bollette.</summary>
public static class CasaBollette
{
    public static string Utenze(this CasaDiProva casa) => $"/api/v1/abitazioni/{casa.Client.AbitazioneId}/utenze";

    public static string Bollette(this CasaDiProva casa) => $"/api/v1/abitazioni/{casa.Client.AbitazioneId}/bollette";

    public static async Task<UtenzaDto> CreaUtenzaAsync(this CasaDiProva casa, UtenzaRichiesta richiesta)
    {
        var risposta = await casa.Client.PostAsync(casa.Utenze(), richiesta);
        risposta.EnsureSuccessStatusCode();
        return (await risposta.Content.ReadFromJsonAsync<UtenzaDto>(ClientAnagrafiche.Json))!;
    }

    public static Task<UtenzaDto> LuceAsync(this CasaDiProva casa, string nome = "Luce casa", int? fornitoreId = null) =>
        casa.CreaUtenzaAsync(new UtenzaRichiesta(nome, TipoUtenza.Luce, fornitoreId, "IT001E12345678"));

    public static async Task<BollettaDto> CreaBollettaAsync(this CasaDiProva casa, BollettaRichiesta richiesta)
    {
        var risposta = await casa.Client.PostAsync(casa.Bollette(), richiesta);
        risposta.EnsureSuccessStatusCode();
        return (await risposta.Content.ReadFromJsonAsync<BollettaDto>(ClientAnagrafiche.Json))!;
    }

    public static Task<HttpResponseMessage> PagaAsync(this CasaDiProva casa, int bollettaId, DateOnly data, int modalitaId) =>
        casa.Client.PostAsync($"{casa.Bollette()}/{bollettaId}/pagamento", new PagamentoRichiesta(data, modalitaId));

    public static async Task<BollettaDto> BollettaAsync(this CasaDiProva casa, int id) =>
        (await casa.Client.Http.GetFromJsonAsync<BollettaDto>($"{casa.Bollette()}/{id}", ClientAnagrafiche.Json))!;

    public static async Task<List<BollettaDto>> ElencoAsync(this CasaDiProva casa, string query = "") =>
        (await casa.Client.Http.GetFromJsonAsync<List<BollettaDto>>(casa.Bollette() + query, ClientAnagrafiche.Json))!;
}

public abstract class BolletteTestBase(DatabaseFixture database) : MovimentiTestBase(database)
{
    protected static readonly DateOnly Novembre1 = new(2026, 11, 1);
    protected static readonly DateOnly Dicembre31 = new(2026, 12, 31);
    protected static readonly DateOnly Gennaio18 = new(2027, 1, 18);
    protected static readonly DateOnly Gennaio20 = new(2027, 1, 20);

    /// <summary>La bolletta luce dello scenario: 01/11–31/12/2026, 420 kWh, 118,60 €, scadenza 20/01/2027.</summary>
    protected static BollettaRichiesta BollettaLuce(int utenzaId, decimal importo = 118.60m) =>
        new(utenzaId, Novembre1, Dicembre31, importo, Gennaio20, Consumo: 420m, NumeroDocumento: "F-123");
}
