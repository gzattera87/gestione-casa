using System.Net;
using System.Net.Http.Json;
using Casa.Api.Abitazioni;
using Casa.Api.Anagrafiche;
using Casa.Api.Movimenti;
using Casa.Domain;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;

namespace Casa.Tests.Anagrafiche;

// fornitori — Gestione, disattivazione invece di cancellazione, condivisione tra membri.
public sealed class FornitoriTests(DatabaseFixture database) : MovimentiTestBase(database)
{
    [Fact]
    public async Task Creazione_fornitore_lo_salva_attivo_e_compare_nell_elenco_ordinato_per_nome()
    {
        var casa = await NuovaCasaAsync();
        await casa.Client.CreaFornitoreAsync("Lidl");

        var risposta = await casa.Client.PostAsync(casa.Client.Fornitori, new FornitoreRichiesta("  Esselunga ", " Via Roma "));

        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        var creato = (await risposta.Content.ReadFromJsonAsync<FornitoreDto>(ClientAnagrafiche.Json))!;
        Assert.True(creato.Id > 0);
        Assert.Equal(("Esselunga", "Via Roma", true), (creato.Nome, creato.Note, creato.Attiva));
        Assert.Equal($"{casa.Client.Fornitori}/{creato.Id}", risposta.Headers.Location?.ToString());
        Assert.Equal(["Esselunga", "Lidl"], (await casa.Client.FornitoriAsync()).Select(f => f.Nome));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Nome_mancante_risponde_400_sul_campo_nome(string nome)
    {
        var casa = await NuovaCasaAsync();

        var risposta = await casa.Client.PostAsync(casa.Client.Fornitori, new FornitoreRichiesta(nome));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        Assert.Contains("\"nome\"", await risposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Nome_troppo_lungo_o_note_troppo_lunghe_rispondono_400()
    {
        var casa = await NuovaCasaAsync();

        var nome = await casa.Client.PostAsync(casa.Client.Fornitori, new FornitoreRichiesta(new string('x', 81)));
        var note = await casa.Client.PostAsync(casa.Client.Fornitori, new FornitoreRichiesta("Esselunga", new string('x', 501)));

        Assert.Equal(HttpStatusCode.BadRequest, nome.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, note.StatusCode);
    }

    [Fact]
    public async Task Nome_duplicato_senza_distinzione_di_maiuscole_risponde_409()
    {
        var casa = await NuovaCasaAsync();
        var esselunga = await casa.Client.CreaFornitoreAsync("Esselunga");
        var lidl = await casa.Client.CreaFornitoreAsync("Lidl");

        var crea = await casa.Client.PostAsync(casa.Client.Fornitori, new FornitoreRichiesta("esselunga"));
        var rinomina = await casa.Client.PutAsync($"{casa.Client.Fornitori}/{lidl.Id}", new FornitoreRichiesta("ESSELUNGA"));
        var stessoNome = await casa.Client.PutAsync($"{casa.Client.Fornitori}/{esselunga.Id}", new FornitoreRichiesta("esselunga"));

        Assert.Equal(HttpStatusCode.Conflict, crea.StatusCode);
        Assert.Contains("esselunga", await crea.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Conflict, rinomina.StatusCode);
        Assert.Equal(HttpStatusCode.OK, stessoNome.StatusCode);
    }

    [Fact]
    public async Task Fornitori_condivisi_tra_membri()
    {
        var anna = await NuovaCasaAsync("Anna");
        var esselunga = await anna.Client.CreaFornitoreAsync("Esselunga");
        var mario = await CaricaAsync(await ClientAnagrafiche.PerAbitazioneAsync(
            await MembroAsync(anna, "Mario"), anna.Client.AbitazioneId));

        Assert.Contains(await mario.Client.FornitoriAsync(), f => f.Id == esselunga.Id);
        var spesa = await mario.CreaAsync(new MovimentoRichiesta(
            TipoMovimento.Uscita, Gennaio10, 45.30m, mario.Categoria("Spesa alimentare"), mario.Conto, FornitoreId: esselunga.Id));
        Assert.Equal("Esselunga", spesa.FornitoreNome);
    }

    [Fact]
    public async Task Eliminazione_di_un_fornitore_usato_lo_disattiva()
    {
        var casa = await NuovaCasaAsync();
        var esselunga = await casa.Client.CreaFornitoreAsync("Esselunga");
        var spesa = await casa.CreaAsync(new MovimentoRichiesta(
            TipoMovimento.Uscita, Gennaio10, 45.30m, casa.Categoria("Spesa alimentare"), casa.Conto, FornitoreId: esselunga.Id));

        var risposta = await casa.Client.Http.DeleteAsync($"{casa.Client.Fornitori}/{esselunga.Id}");

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.False((await risposta.Content.ReadFromJsonAsync<FornitoreDto>(ClientAnagrafiche.Json))!.Attiva);
        Assert.DoesNotContain(await casa.Client.FornitoriAsync(), f => f.Id == esselunga.Id);
        Assert.Contains(await casa.Client.FornitoriAsync("?includiInattive=true"), f => f.Id == esselunga.Id && !f.Attiva);
        // I movimenti esistenti continuano a mostrarlo, ma non lo si propone per i nuovi.
        Assert.Equal("Esselunga", Assert.Single((await casa.MeseAsync(2027, 1)).Movimenti, m => m.Id == spesa.Id).FornitoreNome);
        var nuovo = await casa.PostAsync(new MovimentoRichiesta(
            TipoMovimento.Uscita, Gennaio10, 10m, casa.Categoria("Spesa alimentare"), casa.Conto, FornitoreId: esselunga.Id));
        Assert.Equal(HttpStatusCode.BadRequest, nuovo.StatusCode);
    }

    [Theory]
    [InlineData("categoria")]
    [InlineData("utenza")]
    [InlineData("ricorrenza")]
    public async Task Fornitore_usato_da_categorie_utenze_o_ricorrenze_si_disattiva(string uso)
    {
        var casa = await NuovaCasaAsync();
        var fornitore = await casa.Client.CreaFornitoreAsync("EnergiaX");
        var creazione = uso switch
        {
            "categoria" => await casa.Client.PostAsync(casa.Client.Categorie,
                new CategoriaRichiesta("Luce", TipoMovimento.Uscita, FornitoreId: fornitore.Id)),
            "utenza" => await casa.Client.PostAsync($"/api/v1/abitazioni/{casa.Client.AbitazioneId}/utenze",
                new Api.Utenze.UtenzaRichiesta("Luce casa", TipoUtenza.Luce, fornitore.Id)),
            _ => await casa.Client.PostAsync($"/api/v1/abitazioni/{casa.Client.AbitazioneId}/ricorrenze",
                new Api.Ricorrenze.RicorrenzaRichiesta("Palestra", TipoMovimento.Uscita, 40m, casa.Categoria("Svago"), casa.Conto,
                    FrequenzaRicorrenza.Mensile, 1, new DateOnly(2030, 1, 1), FornitoreId: fornitore.Id)),
        };
        creazione.EnsureSuccessStatusCode();

        var risposta = await casa.Client.Http.DeleteAsync($"{casa.Client.Fornitori}/{fornitore.Id}");

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.Contains(await casa.Client.FornitoriAsync("?includiInattive=true"), f => f.Id == fornitore.Id && !f.Attiva);
    }

    [Fact]
    public async Task Eliminazione_di_un_fornitore_mai_usato_lo_cancella()
    {
        var casa = await NuovaCasaAsync();
        var lidl = await casa.Client.CreaFornitoreAsync("Lidl");

        var risposta = await casa.Client.Http.DeleteAsync($"{casa.Client.Fornitori}/{lidl.Id}");

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.DoesNotContain(await casa.Client.FornitoriAsync("?includiInattive=true"), f => f.Id == lidl.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await casa.Client.Http.GetAsync($"{casa.Client.Fornitori}/{lidl.Id}")).StatusCode);
    }

    [Fact]
    public async Task Riattivazione_lo_rende_di_nuovo_utilizzabile()
    {
        var casa = await NuovaCasaAsync();
        var esselunga = await casa.Client.CreaFornitoreAsync("Esselunga");
        await casa.CreaAsync(new MovimentoRichiesta(
            TipoMovimento.Uscita, Gennaio10, 45.30m, casa.Categoria("Spesa alimentare"), casa.Conto, FornitoreId: esselunga.Id));
        await casa.Client.EliminaFornitoreAsync(esselunga.Id);

        var risposta = await casa.Client.PutAsync($"{casa.Client.Fornitori}/{esselunga.Id}", new FornitoreRichiesta("Esselunga", Attiva: true));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.True((await risposta.Content.ReadFromJsonAsync<FornitoreDto>(ClientAnagrafiche.Json))!.Attiva);
        Assert.Contains(await casa.Client.FornitoriAsync(), f => f.Id == esselunga.Id);
        var nuovo = await casa.PostAsync(new MovimentoRichiesta(
            TipoMovimento.Uscita, Gennaio10, 10m, casa.Categoria("Spesa alimentare"), casa.Conto, FornitoreId: esselunga.Id));
        Assert.Equal(HttpStatusCode.Created, nuovo.StatusCode);
    }

    /// <summary>Un secondo membro entra nell'abitazione di <paramref name="casa"/> con un invito.</summary>
    private async Task<HttpClient> MembroAsync(CasaDiProva casa, string nome)
    {
        var membro = Factory.ClientPer(TokenDiProva.NuovoUid(), nome: nome);
        await ClientAnagrafiche.CreaAsync(membro);
        var invito = await casa.Client.PostAsync(
            $"/api/v1/abitazioni/{casa.Client.AbitazioneId}/inviti", new InvitoRichiesta(RuoloAbitazione.Membro));
        invito.EnsureSuccessStatusCode();
        var link = (await invito.Content.ReadFromJsonAsync<InvitoDto>(ClientAnagrafiche.Json))!.Link;
        (await membro.PostAsync($"/api/v1/inviti/{link[(link.LastIndexOf('/') + 1)..]}/accetta", null)).EnsureSuccessStatusCode();
        return membro;
    }
}
