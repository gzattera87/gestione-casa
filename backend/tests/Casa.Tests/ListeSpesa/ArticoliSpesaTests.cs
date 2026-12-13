using System.Net;
using Casa.Api.ListaSpesa;
using Casa.Tests.Infrastruttura;

namespace Casa.Tests.ListeSpesa;

// lista-spesa — Articoli, duplicati, spunta, ordine, rimozione degli acquistati e isolamento.
public sealed class ArticoliSpesaTests(DatabaseFixture database) : ListeSpesaTestBase(database)
{
    private async Task<(Movimenti.CasaDiProva Mario, Movimenti.CasaDiProva Anna, int Lista)> ConListaAsync()
    {
        var (mario, anna) = await NuovaCoppiaAsync();
        return (mario, anna, (await CreaListaAsync(mario)).Id);
    }

    [Fact]
    public async Task Un_articolo_nuovo_e_da_acquistare_con_il_suo_autore()
    {
        var (mario, anna, lista) = await ConListaAsync();

        var latte = await CreaArticoloAsync(anna, lista, "  Latte ", " 2 l ", " parzialmente scremato ");

        Assert.True(latte.Id > 0);
        Assert.Equal(
            ("Latte", "2 l", "parzialmente scremato", false, "Anna"),
            (latte.Nome, latte.Quantita, latte.Nota, latte.Acquistato, latte.CreatoDaNome));
        Assert.Null(latte.AcquistatoIl);
        Assert.Null(latte.AcquistatoDaNome);
        Assert.Equal(latte, Assert.Single((await ListaAsync(mario, lista)).Articoli));
    }

    [Fact]
    public async Task Quantita_e_nota_vuote_non_si_salvano()
    {
        var (mario, _, lista) = await ConListaAsync();

        var pane = await CreaArticoloAsync(mario, lista, "Pane", "  ", "");

        Assert.Null(pane.Quantita);
        Assert.Null(pane.Nota);
    }

    [Theory]
    [InlineData("nome", 0, 0, 0)]
    [InlineData("nome", 81, 0, 0)]
    [InlineData("quantita", 5, 31, 0)]
    [InlineData("nota", 5, 0, 201)]
    public async Task Campo_non_valido_e_rifiutato(string campo, int nome, int quantita, int nota)
    {
        var (mario, _, lista) = await ConListaAsync();
        var articolo = await CreaArticoloAsync(mario, lista, "Latte");
        var richiesta = new ArticoloSpesaRichiesta(
            new string('a', nome), new string('q', quantita), new string('n', nota));

        await ErroreSulCampoAsync(await mario.Client.PostAsync(Url(mario, $"/{lista}/articoli"), richiesta), campo);
        await ErroreSulCampoAsync(
            await mario.Client.PutAsync(Url(mario, $"/{lista}/articoli/{articolo.Id}"), richiesta), campo);
    }

    [Fact]
    public async Task Un_articolo_gia_da_acquistare_non_si_aggiunge_due_volte()
    {
        var (mario, anna, lista) = await ConListaAsync();
        await CreaArticoloAsync(anna, lista, "Latte");
        var pane = await CreaArticoloAsync(mario, lista, "Pane");

        var aggiunta = await AggiungiAsync(mario, lista, " latte ");
        var rinomina = await mario.Client.PutAsync(
            Url(mario, $"/{lista}/articoli/{pane.Id}"), new ArticoloSpesaRichiesta("LATTE"));

        await ConflittoAsync(aggiunta, "Latte è già nella lista.");
        await ConflittoAsync(rinomina, "Latte è già nella lista.");
        Assert.Equal(["Latte", "Pane"], (await ListaAsync(mario, lista)).Articoli.Select(a => a.Nome));
    }

    [Fact]
    public async Task Un_omonimo_gia_acquistato_non_blocca_l_aggiunta()
    {
        var (mario, _, lista) = await ConListaAsync();
        var vecchio = await CreaArticoloAsync(mario, lista, "Latte");
        (await SpuntaAsync(mario, lista, vecchio.Id)).EnsureSuccessStatusCode();

        var nuovo = await CreaArticoloAsync(mario, lista, "Latte");

        Assert.NotEqual(vecchio.Id, nuovo.Id);
        // La voce acquistata si può ancora annotare senza cambiarle nome.
        var modifica = await mario.Client.PutAsync(
            Url(mario, $"/{lista}/articoli/{vecchio.Id}"), new ArticoloSpesaRichiesta("Latte", Nota: "intero"));
        Assert.Equal(HttpStatusCode.OK, modifica.StatusCode);
        Assert.Equal("intero", (await LeggiAsync<ArticoloSpesaDto>(modifica)).Nota);
    }

    [Fact]
    public async Task Lo_stesso_nome_in_un_altra_lista_e_consentito()
    {
        var (mario, _, lista) = await ConListaAsync();
        var ferramenta = await CreaListaAsync(mario, "Ferramenta");
        await CreaArticoloAsync(mario, ferramenta.Id, "Colla");

        var risposta = await AggiungiAsync(mario, lista, "Colla");

        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
    }

    [Fact]
    public async Task Prima_i_da_acquistare_in_ordine_di_inserimento_poi_gli_acquistati_dal_piu_recente()
    {
        var (mario, _, lista) = await ConListaAsync();
        var pane = await CreaArticoloAsync(mario, lista, "Pane");
        await CreaArticoloAsync(mario, lista, "Latte");
        await CreaArticoloAsync(mario, lista, "Uova");
        var burro = await CreaArticoloAsync(mario, lista, "Burro");
        (await SpuntaAsync(mario, lista, pane.Id)).EnsureSuccessStatusCode();

        Assert.Equal(["Latte", "Uova", "Burro", "Pane"], (await ListaAsync(mario, lista)).Articoli.Select(a => a.Nome));

        (await SpuntaAsync(mario, lista, burro.Id)).EnsureSuccessStatusCode();

        Assert.Equal(["Latte", "Uova", "Burro", "Pane"], (await ListaAsync(mario, lista)).Articoli.Select(a => a.Nome));
        Assert.Equal([false, false, true, true], (await ListaAsync(mario, lista)).Articoli.Select(a => a.Acquistato));
    }

    [Fact]
    public async Task La_spunta_registra_autore_e_data_e_l_annullamento_li_azzera()
    {
        var (mario, anna, lista) = await ConListaAsync();
        var latte = await CreaArticoloAsync(anna, lista, "Latte");

        var risposta = await SpuntaAsync(mario, lista, latte.Id);

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var spuntato = await LeggiAsync<ArticoloSpesaDto>(risposta);
        Assert.True(spuntato.Acquistato);
        Assert.Equal("Mario", spuntato.AcquistatoDaNome);
        Assert.NotNull(spuntato.AcquistatoIl);
        Assert.Equal(spuntato, Assert.Single((await ListaAsync(anna, lista)).Articoli));

        // La seconda spunta, di un altro membro, non cambia nulla.
        var ripetuta = await LeggiAsync<ArticoloSpesaDto>(await SpuntaAsync(anna, lista, latte.Id));
        Assert.Equal(spuntato, ripetuta);

        var annullato = await LeggiAsync<ArticoloSpesaDto>(await SpuntaAsync(mario, lista, latte.Id, false));
        Assert.False(annullato.Acquistato);
        Assert.Null(annullato.AcquistatoIl);
        Assert.Null(annullato.AcquistatoDaNome);
    }

    [Fact]
    public async Task Non_si_riporta_da_acquistare_se_c_e_un_omonimo()
    {
        var (mario, _, lista) = await ConListaAsync();
        var vecchio = await CreaArticoloAsync(mario, lista, "Latte");
        (await SpuntaAsync(mario, lista, vecchio.Id)).EnsureSuccessStatusCode();
        await CreaArticoloAsync(mario, lista, "latte");

        var risposta = await SpuntaAsync(mario, lista, vecchio.Id, false);

        await ConflittoAsync(risposta, "latte è già nella lista.");
        Assert.True((await ListaAsync(mario, lista)).Articoli.Single(a => a.Id == vecchio.Id).Acquistato);
    }

    [Fact]
    public async Task Un_articolo_si_modifica_e_si_elimina()
    {
        var (mario, anna, lista) = await ConListaAsync();
        var latte = await CreaArticoloAsync(mario, lista, "Latte");

        var modifica = await anna.Client.PutAsync(
            Url(anna, $"/{lista}/articoli/{latte.Id}"), new ArticoloSpesaRichiesta("latte", "x3"));
        Assert.Equal(HttpStatusCode.OK, modifica.StatusCode);
        var modificato = await LeggiAsync<ArticoloSpesaDto>(modifica);
        Assert.Equal(("latte", "x3", "Mario"), (modificato.Nome, modificato.Quantita, modificato.CreatoDaNome));

        var eliminazione = await anna.Client.Http.DeleteAsync(Url(anna, $"/{lista}/articoli/{latte.Id}"));

        Assert.Equal(HttpStatusCode.NoContent, eliminazione.StatusCode);
        Assert.Empty((await ListaAsync(mario, lista)).Articoli);
    }

    [Fact]
    public async Task Rimuovi_acquistati_tocca_solo_gli_acquistati_della_lista_indicata()
    {
        var (mario, anna, lista) = await ConListaAsync();
        var ferramenta = await CreaListaAsync(mario, "Ferramenta");
        var colla = await CreaArticoloAsync(mario, ferramenta.Id, "Colla");
        (await SpuntaAsync(mario, ferramenta.Id, colla.Id)).EnsureSuccessStatusCode();
        foreach (var nome in new[] { "Pane", "Latte", "Uova", "Burro", "Sale" })
        {
            var articolo = await CreaArticoloAsync(mario, lista, nome);
            if (nome is "Pane" or "Uova" or "Sale")
            {
                (await SpuntaAsync(mario, lista, articolo.Id)).EnsureSuccessStatusCode();
            }
        }

        var risposta = await anna.Client.Http.DeleteAsync(Url(anna, $"/{lista}/articoli/acquistati"));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.Equal(3, (await LeggiAsync<RimozioneAcquistatiDto>(risposta)).Rimossi);
        Assert.Equal(["Latte", "Burro"], (await ListaAsync(mario, lista)).Articoli.Select(a => a.Nome));
        Assert.Single((await ListaAsync(mario, ferramenta.Id)).Articoli);
    }

    [Fact]
    public async Task Un_articolo_si_raggiunge_solo_dalla_sua_lista()
    {
        var (mario, _, lista) = await ConListaAsync();
        var ferramenta = await CreaListaAsync(mario, "Ferramenta");
        var latte = await CreaArticoloAsync(mario, lista, "Latte");
        var articolo = $"/{ferramenta.Id}/articoli/{latte.Id}";

        HttpResponseMessage[] risposte =
        [
            await mario.Client.PutAsync(Url(mario, articolo), new ArticoloSpesaRichiesta("Pane")),
            await mario.Client.PutAsync(Url(mario, $"{articolo}/acquistato"), new AcquistatoRichiesta(true)),
            await mario.Client.Http.DeleteAsync(Url(mario, articolo)),
        ];

        Assert.All(risposte, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Equal(latte, Assert.Single((await ListaAsync(mario, lista)).Articoli));
    }

    [Fact]
    public async Task La_lista_di_un_altra_abitazione_non_riceve_articoli()
    {
        var (mario, _, lista) = await ConListaAsync();
        var latte = await CreaArticoloAsync(mario, lista, "Latte");
        var alMare = await NuovaCasaAsync("Luca");

        HttpResponseMessage[] risposte =
        [
            await AggiungiAsync(alMare, lista, "Pane"),
            await alMare.Client.PutAsync(Url(alMare, $"/{lista}/articoli/{latte.Id}"), new ArticoloSpesaRichiesta("Pane")),
            await SpuntaAsync(alMare, lista, latte.Id),
            await alMare.Client.Http.DeleteAsync(Url(alMare, $"/{lista}/articoli/{latte.Id}")),
            await alMare.Client.Http.DeleteAsync(Url(alMare, $"/{lista}/articoli/acquistati")),
        ];

        Assert.All(risposte, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Equal(latte, Assert.Single((await ListaAsync(mario, lista)).Articoli));
    }
}
