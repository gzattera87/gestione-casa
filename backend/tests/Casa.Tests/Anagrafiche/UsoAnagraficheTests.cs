using System.Net;
using Casa.Api.Anagrafiche;
using Casa.Domain;
using Casa.Infrastructure.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Microsoft.Extensions.DependencyInjection;

namespace Casa.Tests.Anagrafiche;

/// <summary>
/// Anagrafiche usate da movimenti: i movimenti arrivano con add-movimenti, qui l'uso è simulato
/// sostituendo <see cref="IUsoAnagrafiche"/>.
/// </summary>
[Collection(DatabaseCollection.Nome)]
public sealed class UsoAnagraficheTests(DatabaseFixture database) : IAsyncLifetime
{
    private sealed class UsoFinto : IUsoAnagrafiche
    {
        public HashSet<int> Categorie { get; } = [];
        public HashSet<int> Modalita { get; } = [];

        public Task<bool> CategoriaUsataAsync(int categoriaId, CancellationToken cancellationToken) =>
            Task.FromResult(Categorie.Contains(categoriaId));

        public Task<bool> ModalitaPagamentoUsataAsync(int modalitaPagamentoId, CancellationToken cancellationToken) =>
            Task.FromResult(Modalita.Contains(modalitaPagamentoId));

        public Task<bool> FornitoreUsatoAsync(int fornitoreId, CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<bool> UtenzaUsataAsync(int utenzaId, CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<bool> ContoUsatoAsync(int contoId, CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<bool> CategoriaUtenzaUsataAsync(int categoriaUtenzaId, CancellationToken cancellationToken) =>
            Task.FromResult(false);
    }

    private readonly UsoFinto _uso = new();
    private CasaApiFactory _factory = null!;
    private ClientAnagrafiche _client = null!;

    public async Task InitializeAsync()
    {
        _factory = new CasaApiFactory(database, s => s.AddSingleton<IUsoAnagrafiche>(_uso));
        await _factory.MigraAsync();
        _client = await ClientAnagrafiche.CreaAsync(_factory.ClientPer(TokenDiProva.NuovoUid()));
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Eliminare_una_categoria_usata_la_disattiva()
    {
        var animali = await _client.CreaCategoriaAsync("Animali");
        _uso.Categorie.Add(animali.Id);

        var risposta = await _client.Http.DeleteAsync($"{_client.Categorie}/{animali.Id}");

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.DoesNotContain(await _client.CategorieAsync(), c => c.Id == animali.Id);
        Assert.Contains(await _client.CategorieAsync("?includiInattive=true"), c => c.Id == animali.Id && !c.Attiva);
    }

    [Fact]
    public async Task Categoria_usata_non_cambia_tipo()
    {
        var animali = await _client.CreaCategoriaAsync("Animali");
        _uso.Categorie.Add(animali.Id);

        var risposta = await _client.PutAsync($"{_client.Categorie}/{animali.Id}", new CategoriaRichiesta("Animali", TipoMovimento.Entrata));

        Assert.Equal(HttpStatusCode.Conflict, risposta.StatusCode);
        Assert.Equal(TipoMovimento.Uscita, (await _client.CategorieAsync()).Single(c => c.Id == animali.Id).Tipo);
    }

    [Fact]
    public async Task Eliminare_la_predefinita_usata_la_disattiva_e_toglie_il_flag()
    {
        var conto = (await _client.ModalitaAsync()).Single(m => m.Predefinita);
        _uso.Modalita.Add(conto.Id);

        var risposta = await _client.Http.DeleteAsync($"{_client.Modalita}/{conto.Id}");

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        var dopo = (await _client.ModalitaAsync("?includiInattive=true")).Single(m => m.Id == conto.Id);
        Assert.False(dopo.Attiva);
        Assert.False(dopo.Predefinita);
    }
}

/// <summary>Uso delle anagrafiche con l'implementazione reale di <see cref="IUsoAnagrafiche"/>.</summary>
public sealed class UsoAnagraficheRealeTests(DatabaseFixture database) : ApiTestBase(database)
{
    [Fact]
    public async Task Modalita_abituale_di_una_categoria_si_disattiva_e_la_categoria_mantiene_l_associazione()
    {
        var client = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));
        var bancomat = await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Bancomat", TipoModalita.Carta));
        var spesa = (await client.CategorieAsync()).Single(c => c.Nome == "Spesa alimentare");
        var associa = await client.PutAsync($"{client.Categorie}/{spesa.Id}",
            new CategoriaRichiesta(spesa.Nome, spesa.Tipo, spesa.Icona, spesa.Colore, ModalitaPagamentoId: bancomat.Id));
        associa.EnsureSuccessStatusCode();

        var risposta = await client.Http.DeleteAsync($"{client.Modalita}/{bancomat.Id}");

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.Contains(await client.ModalitaAsync("?includiInattive=true"), m => m.Id == bancomat.Id && !m.Attiva);
        Assert.DoesNotContain(await client.ModalitaAsync(), m => m.Id == bancomat.Id);
        var dopo = (await client.CategorieAsync()).Single(c => c.Id == spesa.Id);
        Assert.Equal(bancomat.Id, dopo.ModalitaPagamentoId);
    }

    [Fact]
    public async Task Modalita_usata_solo_da_una_ricorrenza_si_disattiva_e_non_si_cancella()
    {
        var client = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));
        var bancomat = await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Bancomat", TipoModalita.Carta));
        var casa = (await client.CategorieAsync()).Single(c => c.Nome == "Casa");
        await Ricorrenze.RicorrenzeDbTests.InserisciRicorrenzaAsync(Factory, client, 2, casa.Id, bancomat.Id, null);

        var risposta = await client.Http.DeleteAsync($"{client.Modalita}/{bancomat.Id}");

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.Contains(await client.ModalitaAsync("?includiInattive=true"), m => m.Id == bancomat.Id && !m.Attiva);
    }

    [Fact]
    public async Task Categoria_usata_solo_da_una_ricorrenza_si_disattiva_e_non_si_cancella()
    {
        var client = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));
        var animali = await client.CreaCategoriaAsync("Animali");
        var conto = (await client.ModalitaAsync()).Single(m => m.Nome == "Conto corrente");
        await Ricorrenze.RicorrenzeDbTests.InserisciRicorrenzaAsync(Factory, client, 2, animali.Id, conto.Id, null, "Veterinario");

        var risposta = await client.Http.DeleteAsync($"{client.Categorie}/{animali.Id}");

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.Contains(await client.CategorieAsync("?includiInattive=true"), c => c.Id == animali.Id && !c.Attiva);
    }
}
