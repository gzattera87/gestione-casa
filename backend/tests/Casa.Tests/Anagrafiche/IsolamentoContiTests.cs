using System.Net;
using Casa.Api.Abitazioni;
using Casa.Api.Anagrafiche;
using Casa.Domain;
using Casa.Tests.Abitazioni;
using Casa.Tests.Infrastruttura;
using System.Net.Http.Json;

namespace Casa.Tests.Anagrafiche;

// conti — Isolamento conti tra abitazioni, Collegamento delle modalità ("Conto di un'altra abitazione").
public sealed class IsolamentoContiTests(DatabaseFixture database) : AbitazioniTestBase(database)
{
    /// <summary>Lo stesso utente membro di "Casa Milano" e "Casa al mare", con un conto in ciascuna.</summary>
    private async Task<(ClientAnagrafiche Milano, ClientAnagrafiche Mare)> DueAbitazioniAsync()
    {
        var milano = await NuovoUtenteAsync("Mario");
        var nuova = await milano.PostAsync("/api/v1/abitazioni", new AbitazioneRichiesta("Casa al mare"));
        nuova.EnsureSuccessStatusCode();
        var mareId = (await nuova.Content.ReadFromJsonAsync<AbitazioneDto>(ClientAnagrafiche.Json))!.Id;
        return (milano, await ClientAnagrafiche.PerAbitazioneAsync(milano.Http, mareId));
    }

    [Fact]
    public async Task Conto_di_un_altra_abitazione_risponde_404_su_lettura_modifica_ed_eliminazione()
    {
        var (milano, mare) = await DueAbitazioniAsync();
        var contoMare = await mare.CreaContoAsync("Conto mare");
        var url = $"{milano.Conti}/{contoMare.Id}";

        var leggi = await milano.Http.GetAsync(url);
        var modifica = await milano.PutAsync(url, new ContoRichiesta("Rubato"));
        var elimina = await milano.Http.DeleteAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, leggi.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, modifica.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, elimina.StatusCode);
        Assert.DoesNotContain(await milano.ContiAsync("?includiInattivi=true"), c => c.Id == contoMare.Id);
        Assert.Equal("Conto mare", (await mare.ContoAsync(contoMare.Id)).Nome);
    }

    [Fact]
    public async Task Utente_non_membro_riceve_404()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var anna = await NuovoUtenteAsync("Anna");

        var elenco = await anna.Http.GetAsync($"/api/v1/abitazioni/{mario.AbitazioneId}/conti");
        var saldi = await anna.Http.GetAsync($"/api/v1/abitazioni/{mario.AbitazioneId}/conti/saldi");

        Assert.Equal(HttpStatusCode.NotFound, elenco.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, saldi.StatusCode);
    }

    [Fact]
    public async Task Modalita_collegata_a_conto_di_un_altra_abitazione_risponde_400_e_non_salva()
    {
        var (milano, mare) = await DueAbitazioniAsync();
        var contoMare = await mare.CreaContoAsync("Conto mare");
        var contanti = (await milano.ModalitaAsync()).Single(m => m.Tipo == TipoModalita.Contanti);

        var nuova = await milano.PostAsync(milano.Modalita, new ModalitaPagamentoRichiesta("Carta", TipoModalita.Carta, ContoId: contoMare.Id));
        var modifica = await milano.PutAsync($"{milano.Modalita}/{contanti.Id}",
            new ModalitaPagamentoRichiesta(contanti.Nome, contanti.Tipo, ContoId: contoMare.Id));

        Assert.Equal(HttpStatusCode.BadRequest, nuova.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, modifica.StatusCode);
        Assert.DoesNotContain(await milano.ModalitaAsync(), m => m.Nome == "Carta");
        Assert.Null((await milano.ModalitaAsync()).Single(m => m.Id == contanti.Id).ContoId);
        Assert.Empty((await mare.ContoAsync(contoMare.Id)).Modalita);
    }

    [Fact]
    public async Task Riordino_con_conti_di_un_altra_abitazione_risponde_400()
    {
        var (milano, mare) = await DueAbitazioniAsync();
        var contoMare = await mare.CreaContoAsync("Conto mare");

        var risposta = await milano.PutAsync($"{milano.Conti}/ordine", new List<VoceOrdine> { new(contoMare.Id, 0) });

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }
}
