using System.Net.Http.Json;
using Casa.Api.Anagrafiche;
using Casa.Api.Movimenti;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Microsoft.Extensions.DependencyInjection;

namespace Casa.Tests.Movimenti;

/// <summary>Utente con la sua "Casa mia" e le anagrafiche iniziali già caricate.</summary>
public sealed class CasaDiProva
{
    public required ClientAnagrafiche Client { get; init; }
    public required List<CategoriaDto> Categorie { get; init; }
    public required List<ModalitaPagamentoDto> Modalita { get; init; }

    public string Movimenti => $"/api/v1/abitazioni/{Client.AbitazioneId}/movimenti";
    public string Saldi => $"/api/v1/abitazioni/{Client.AbitazioneId}/modalita-pagamento/saldi";

    public int Categoria(string nome) => Categorie.Single(c => c.Nome == nome).Id;
    public int ModalitaId(string nome) => Modalita.Single(m => m.Nome == nome).Id;
    public int Conto => ModalitaId("Conto corrente");
    public int Contanti => ModalitaId("Contanti");

    public Task<HttpResponseMessage> PostAsync(MovimentoRichiesta richiesta) => Client.PostAsync(Movimenti, richiesta);

    public async Task<MovimentoDto> CreaAsync(MovimentoRichiesta richiesta)
    {
        var risposta = await PostAsync(richiesta);
        risposta.EnsureSuccessStatusCode();
        return (await risposta.Content.ReadFromJsonAsync<MovimentoDto>(ClientAnagrafiche.Json))!;
    }

    public Task<MovimentoDto> UscitaAsync(decimal importo, DateOnly data, string categoria = "Spesa alimentare", int? modalita = null, string? descrizione = null) =>
        CreaAsync(new MovimentoRichiesta(TipoMovimento.Uscita, data, importo, Categoria(categoria), modalita ?? Conto, Descrizione: descrizione));

    public Task<MovimentoDto> EntrataAsync(decimal importo, DateOnly data, string categoria = "Stipendio", int? modalita = null) =>
        CreaAsync(new MovimentoRichiesta(TipoMovimento.Entrata, data, importo, Categoria(categoria), modalita ?? Conto));

    public Task<MovimentoDto> GirocontoAsync(decimal importo, DateOnly data, int da, int a) =>
        CreaAsync(new MovimentoRichiesta(TipoMovimento.Giroconto, data, importo, null, da, a));

    public async Task<MovimentiMeseDto> MeseAsync(int anno, int mese, string filtri = "") =>
        (await Client.Http.GetFromJsonAsync<MovimentiMeseDto>($"{Movimenti}?anno={anno}&mese={mese}{filtri}", ClientAnagrafiche.Json))!;

    public async Task<SaldiDto> SaldiAsync() =>
        (await Client.Http.GetFromJsonAsync<SaldiDto>(Saldi, ClientAnagrafiche.Json))!;
}

public abstract class MovimentiTestBase(DatabaseFixture database, Action<IServiceCollection>? servizi = null)
    : ApiTestBase(database, servizi)
{
    protected static readonly DateOnly Gennaio10 = new(2027, 1, 10);

    protected async Task<CasaDiProva> NuovaCasaAsync(string nome = "Mario Rossi")
    {
        var client = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid(), nome: nome));
        return await CaricaAsync(client);
    }

    protected static async Task<CasaDiProva> CaricaAsync(ClientAnagrafiche client) => new()
    {
        Client = client,
        Categorie = await client.CategorieAsync("?includiInattive=true"),
        Modalita = await client.ModalitaAsync("?includiInattive=true"),
    };
}
