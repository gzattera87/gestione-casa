using Casa.Domain;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.Anagrafiche;

// 4.4 — Dati iniziali creati una volta sola per ogni nuova abitazione
public sealed class DatiInizialiTests(DatabaseFixture database) : ApiTestBase(database)
{
    private readonly DatabaseFixture _database = database;

    [Fact]
    public async Task Nuova_abitazione_ha_categorie_e_modalita_iniziali()
    {
        var client = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));

        var categorie = await client.CategorieAsync();
        var modalita = await client.ModalitaAsync();

        Assert.Equal(
            ["Stipendio", "Rimborsi utenze", "Altre entrate"],
            categorie.Where(c => c.Tipo == TipoMovimento.Entrata).Select(c => c.Nome));
        Assert.Equal(
            ["Spesa alimentare", "Casa", "Utenze", "Trasporti", "Salute", "Svago", "Altre uscite"],
            categorie.Where(c => c.Tipo == TipoMovimento.Uscita).Select(c => c.Nome));
        Assert.Equal(["Rimborsi utenze", "Utenze"], categorie.Where(c => c.DiSistema).Select(c => c.Nome).Order());

        Assert.Equal(["Conto corrente", "Contanti"], modalita.Select(m => m.Nome));
        var predefinita = Assert.Single(modalita, m => m.Predefinita);
        Assert.Equal("Conto corrente", predefinita.Nome);
        Assert.Equal(TipoModalita.Conto, predefinita.Tipo);
    }

    // conti — Conto iniziale; modalita-pagamento — Modalità iniziali.
    [Fact]
    public async Task Nuova_abitazione_ha_il_conto_comune_con_la_modalita_omonima_collegata()
    {
        var client = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));

        var conto = Assert.Single(await client.ContiAsync());
        var modalita = await client.ModalitaAsync();

        Assert.Equal("Conto corrente", conto.Nome);
        Assert.Empty(conto.Intestatari);
        Assert.Equal(["Conto corrente"], conto.Modalita.Select(m => m.Nome));
        Assert.Equal(conto.Id, modalita.Single(m => m.Nome == "Conto corrente").ContoId);
        Assert.Equal("Conto corrente", modalita.Single(m => m.Nome == "Conto corrente").ContoNome);
        Assert.Null(modalita.Single(m => m.Nome == "Contanti").ContoId);
    }

    [Fact]
    public async Task Accessi_successivi_non_duplicano_i_dati_iniziali()
    {
        var uid = TokenDiProva.NuovoUid();
        var client = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(uid));
        await client.Http.GetAsync("/api/v1/me");
        // Nuova istanza: cache vuota, il provisioning ripassa dal database.
        await using var altraIstanza = new CasaApiFactory(_database);
        await altraIstanza.ClientPer(uid).GetAsync("/api/v1/me");

        var (categorie, modalita, conti) = await ConDbAsync(async db => (
            await db.Categorie.IgnoreQueryFilters().CountAsync(c => c.AbitazioneId == client.AbitazioneId),
            await db.ModalitaPagamento.IgnoreQueryFilters().CountAsync(m => m.AbitazioneId == client.AbitazioneId),
            await db.Conti.IgnoreQueryFilters().CountAsync(c => c.AbitazioneId == client.AbitazioneId)));
        Assert.Equal(10, categorie);
        Assert.Equal(2, modalita);
        Assert.Equal(1, conti);
    }

    // categorie-utenza — Categoria utenza iniziale.
    [Fact]
    public async Task Nuova_abitazione_ha_la_categoria_utenze_spesa_energetica()
    {
        var client = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));

        var categorie = await ConDbAsync(db => db.CategorieUtenza.IgnoreQueryFilters()
            .Where(c => c.AbitazioneId == client.AbitazioneId)
            .ToListAsync());

        var categoria = Assert.Single(categorie);
        Assert.Equal(("Spesa energetica", true), (categoria.Nome, categoria.Attiva));
    }

    [Fact]
    public async Task Ogni_abitazione_ha_i_propri_dati_iniziali()
    {
        var anna = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));
        var mario = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));

        var idAnna = (await anna.CategorieAsync()).Select(c => c.Id);
        var idMario = (await mario.CategorieAsync()).Select(c => c.Id);

        Assert.Empty(idAnna.Intersect(idMario));
    }
}
