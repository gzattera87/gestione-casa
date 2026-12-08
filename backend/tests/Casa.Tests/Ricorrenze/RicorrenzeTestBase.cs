using System.Net.Http.Json;
using Casa.Api.Abitazioni;
using Casa.Api.Ricorrenze;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Casa.Tests.Ricorrenze;

/// <summary>Chiamate alle ricorrenze di una <see cref="CasaDiProva"/>.</summary>
public static class RicorrenzeCasa
{
    public static string Ricorrenze(this CasaDiProva casa) => $"/api/v1/abitazioni/{casa.Client.AbitazioneId}/ricorrenze";

    public static RicorrenzaRichiesta Affitto(this CasaDiProva casa, DateOnly inizio, decimal importo = 750m) =>
        new("Affitto", TipoMovimento.Uscita, importo, casa.Categoria("Casa"), casa.Conto, FrequenzaRicorrenza.Mensile, 1, inizio);

    public static async Task<RicorrenzaDto> CreaRicorrenzaAsync(this CasaDiProva casa, RicorrenzaRichiesta richiesta)
    {
        var risposta = await casa.Client.PostAsync(casa.Ricorrenze(), richiesta);
        risposta.EnsureSuccessStatusCode();
        return (await risposta.Content.ReadFromJsonAsync<RicorrenzaDto>(ClientAnagrafiche.Json))!;
    }

    public static async Task<RicorrenzaDto> RicorrenzaAsync(this CasaDiProva casa, int id) =>
        (await casa.Client.Http.GetFromJsonAsync<RicorrenzaDto>($"{casa.Ricorrenze()}/{id}", ClientAnagrafiche.Json))!;

    public static async Task<EsecuzioneDto> EseguiAsync(this CasaDiProva casa)
    {
        var risposta = await casa.Client.Http.PostAsync($"{casa.Ricorrenze()}/esegui", null);
        risposta.EnsureSuccessStatusCode();
        return (await risposta.Content.ReadFromJsonAsync<EsecuzioneDto>(ClientAnagrafiche.Json))!;
    }

    /// <summary>POST di un'azione (salta, sospendi, riattiva) sulla ricorrenza.</summary>
    public static Task<HttpResponseMessage> AzioneAsync(this CasaDiProva casa, int id, string azione, object? body = null) =>
        body is null
            ? casa.Client.Http.PostAsync($"{casa.Ricorrenze()}/{id}/{azione}", null)
            : casa.Client.PostAsync($"{casa.Ricorrenze()}/{id}/{azione}", body);
}

/// <summary>API con un orologio finto: <see cref="Adesso"/> imposta "oggi" (mezzogiorno, ora italiana).</summary>
public abstract class RicorrenzeTestBase : MovimentiTestBase
{
    private readonly FakeTimeProvider _tempo;

    protected RicorrenzeTestBase(DatabaseFixture database) : this(database, new FakeTimeProvider()) { }

    private RicorrenzeTestBase(DatabaseFixture database, FakeTimeProvider tempo)
        : base(database, s => s.AddSingleton<TimeProvider>(tempo))
    {
        _tempo = tempo;
        Oggi(new DateOnly(2027, 1, 1));
    }

    protected void Oggi(DateOnly data) =>
        _tempo.SetUtcNow(new DateTimeOffset(data.ToDateTime(new TimeOnly(11, 0)), TimeSpan.Zero));

    /// <summary>"Anna", invitata come membro nella casa: il client HTTP con cui agisce.</summary>
    protected async Task<HttpClient> MembroAsync(CasaDiProva casa)
    {
        var anna = Factory.ClientPer(TokenDiProva.NuovoUid(), nome: "Anna");
        await ClientAnagrafiche.CreaAsync(anna);
        var invito = await casa.Client.PostAsync(
            $"/api/v1/abitazioni/{casa.Client.AbitazioneId}/inviti", new InvitoRichiesta(RuoloAbitazione.Membro));
        invito.EnsureSuccessStatusCode();
        var link = (await invito.Content.ReadFromJsonAsync<InvitoDto>(ClientAnagrafiche.Json))!.Link;
        (await anna.PostAsync($"/api/v1/inviti/{link[(link.LastIndexOf('/') + 1)..]}/accetta", null)).EnsureSuccessStatusCode();
        return anna;
    }
}
