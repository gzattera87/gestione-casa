using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Casa.Api.Anagrafiche;
using Casa.Domain;

namespace Casa.Tests.Anagrafiche;

/// <summary>Client HTTP di un utente, legato alla sua prima abitazione ("Casa mia").</summary>
public sealed class ClientAnagrafiche
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private ClientAnagrafiche(HttpClient http, int utenteId, int abitazioneId)
    {
        Http = http;
        UtenteId = utenteId;
        AbitazioneId = abitazioneId;
    }

    public HttpClient Http { get; }
    public int UtenteId { get; }
    public int AbitazioneId { get; }

    public string Categorie => $"/api/v1/abitazioni/{AbitazioneId}/categorie";
    public string Modalita => $"/api/v1/abitazioni/{AbitazioneId}/modalita-pagamento";
    public string Fornitori => $"/api/v1/abitazioni/{AbitazioneId}/fornitori";

    public string CategorieUtenza => $"/api/v1/abitazioni/{AbitazioneId}/categorie-utenza";

    public static async Task<ClientAnagrafiche> CreaAsync(HttpClient http)
    {
        var me = await http.GetFromJsonAsync<MeTests.MeRisposta>("/api/v1/me");
        return new ClientAnagrafiche(http, me!.Id, me.Abitazioni[0].Id);
    }

    /// <summary>Lo stesso utente, legato a un'altra delle sue abitazioni.</summary>
    public static async Task<ClientAnagrafiche> PerAbitazioneAsync(HttpClient http, int abitazioneId)
    {
        var me = await http.GetFromJsonAsync<MeTests.MeRisposta>("/api/v1/me");
        return new ClientAnagrafiche(http, me!.Id, me.Abitazioni.Single(a => a.Id == abitazioneId).Id);
    }

    public Task<HttpResponseMessage> PostAsync<T>(string url, T body) => Http.PostAsJsonAsync(url, body, Json);

    public Task<HttpResponseMessage> PutAsync<T>(string url, T body) => Http.PutAsJsonAsync(url, body, Json);

    public async Task<List<CategoriaDto>> CategorieAsync(string query = "") =>
        (await Http.GetFromJsonAsync<List<CategoriaDto>>(Categorie + query, Json))!;

    public async Task<List<ModalitaPagamentoDto>> ModalitaAsync(string query = "") =>
        (await Http.GetFromJsonAsync<List<ModalitaPagamentoDto>>(Modalita + query, Json))!;

    public async Task<CategoriaDto> CreaCategoriaAsync(string nome, TipoMovimento tipo = TipoMovimento.Uscita)
    {
        var risposta = await PostAsync(Categorie, new CategoriaRichiesta(nome, tipo));
        risposta.EnsureSuccessStatusCode();
        return (await risposta.Content.ReadFromJsonAsync<CategoriaDto>(Json))!;
    }

    public async Task<List<CategoriaUtenzaDto>> CategorieUtenzaAsync(string query = "") =>
        (await Http.GetFromJsonAsync<List<CategoriaUtenzaDto>>(CategorieUtenza + query, Json))!;

    public async Task<CategoriaUtenzaDto> CreaCategoriaUtenzaAsync(string nome)
    {
        var risposta = await PostAsync(CategorieUtenza, new CategoriaUtenzaRichiesta(nome));
        risposta.EnsureSuccessStatusCode();
        return (await risposta.Content.ReadFromJsonAsync<CategoriaUtenzaDto>(Json))!;
    }

    public async Task<List<FornitoreDto>> FornitoriAsync(string query = "") =>
        (await Http.GetFromJsonAsync<List<FornitoreDto>>(Fornitori + query, Json))!;

    public async Task<FornitoreDto> CreaFornitoreAsync(string nome, string? note = null)
    {
        var risposta = await PostAsync(Fornitori, new FornitoreRichiesta(nome, note));
        risposta.EnsureSuccessStatusCode();
        return (await risposta.Content.ReadFromJsonAsync<FornitoreDto>(Json))!;
    }

    /// <summary>Elimina il fornitore: se è usato viene solo disattivato.</summary>
    public async Task EliminaFornitoreAsync(int id) =>
        (await Http.DeleteAsync($"{Fornitori}/{id}")).EnsureSuccessStatusCode();

    public async Task<ModalitaPagamentoDto> CreaModalitaAsync(ModalitaPagamentoRichiesta richiesta)
    {
        var risposta = await PostAsync(Modalita, richiesta);
        risposta.EnsureSuccessStatusCode();
        return (await risposta.Content.ReadFromJsonAsync<ModalitaPagamentoDto>(Json))!;
    }

    public string Conti => $"/api/v1/abitazioni/{AbitazioneId}/conti";

    public async Task<List<ContoDto>> ContiAsync(string query = "") =>
        (await Http.GetFromJsonAsync<List<ContoDto>>(Conti + query, Json))!;

    public async Task<ContoDto> ContoAsync(int id) =>
        (await Http.GetFromJsonAsync<ContoDto>($"{Conti}/{id}", Json))!;

    public async Task<ContoDto> CreaContoAsync(ContoRichiesta richiesta)
    {
        var risposta = await PostAsync(Conti, richiesta);
        risposta.EnsureSuccessStatusCode();
        return (await risposta.Content.ReadFromJsonAsync<ContoDto>(Json))!;
    }

    public Task<ContoDto> CreaContoAsync(string nome, params int[] intestatari) =>
        CreaContoAsync(new ContoRichiesta(nome, IntestatariUtenteIds: [.. intestatari]));

    public async Task<SaldiContiDto> SaldiContiAsync() =>
        (await Http.GetFromJsonAsync<SaldiContiDto>($"{Conti}/saldi", Json))!;
}
