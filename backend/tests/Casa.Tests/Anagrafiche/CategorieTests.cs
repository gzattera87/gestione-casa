using System.Net;
using System.Net.Http.Json;
using Casa.Api.Anagrafiche;
using Casa.Domain;
using Casa.Tests.Infrastruttura;

namespace Casa.Tests.Anagrafiche;

public sealed class CategorieTests(DatabaseFixture database) : ApiTestBase(database)
{
    private Task<ClientAnagrafiche> NuovoUtenteAsync() =>
        ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));

    [Fact]
    public async Task Creazione_restituisce_201_con_Location_e_compare_tra_le_uscite()
    {
        var client = await NuovoUtenteAsync();

        var risposta = await client.PostAsync(client.Categorie, new CategoriaRichiesta("Animali", TipoMovimento.Uscita, "paw", "#a1b2c3"));

        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        var creata = (await risposta.Content.ReadFromJsonAsync<CategoriaDto>(ClientAnagrafiche.Json))!;
        Assert.True(creata.Id > 0);
        Assert.True(creata.Attiva);
        Assert.Equal("#A1B2C3", creata.Colore);
        Assert.Equal($"{client.Categorie}/{creata.Id}", risposta.Headers.Location?.ToString());

        var uscite = await client.CategorieAsync("?tipo=Uscita");
        Assert.Equal("Animali", uscite[^1].Nome);
        Assert.DoesNotContain(await client.CategorieAsync("?tipo=Entrata"), c => c.Id == creata.Id);
    }

    // 4.1 — Duplicato nome → 409
    [Fact]
    public async Task Nome_duplicato_dello_stesso_tipo_senza_distinzione_di_maiuscole_risponde_409()
    {
        var client = await NuovoUtenteAsync();

        var risposta = await client.PostAsync(client.Categorie, new CategoriaRichiesta("  spesa ALIMENTARE ", TipoMovimento.Uscita));

        Assert.Equal(HttpStatusCode.Conflict, risposta.StatusCode);
        Assert.Equal("application/problem+json", risposta.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Rinomina_su_un_nome_esistente_risponde_409()
    {
        var client = await NuovoUtenteAsync();
        var animali = await client.CreaCategoriaAsync("Animali");

        var risposta = await client.PutAsync($"{client.Categorie}/{animali.Id}", new CategoriaRichiesta("svago", TipoMovimento.Uscita));

        Assert.Equal(HttpStatusCode.Conflict, risposta.StatusCode);
    }

    [Fact]
    public async Task Stesso_nome_con_tipo_diverso_e_accettato()
    {
        var client = await NuovoUtenteAsync();
        await client.CreaCategoriaAsync("Rimborsi", TipoMovimento.Uscita);

        var risposta = await client.PostAsync(client.Categorie, new CategoriaRichiesta("Rimborsi", TipoMovimento.Entrata));

        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
    }

    [Theory]
    [InlineData("", "#FFFFFF")]
    [InlineData("Colore sbagliato", "rosso")]
    [InlineData("Colore corto", "#FFF")]
    public async Task Richiesta_non_valida_risponde_400(string nome, string colore)
    {
        var client = await NuovoUtenteAsync();

        var risposta = await client.PostAsync(client.Categorie, new CategoriaRichiesta(nome, TipoMovimento.Uscita, Colore: colore));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Nome_troppo_lungo_risponde_400()
    {
        var client = await NuovoUtenteAsync();

        var risposta = await client.PostAsync(client.Categorie, new CategoriaRichiesta(new string('x', 61), TipoMovimento.Uscita));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Categoria_mai_usata_si_cancella()
    {
        var client = await NuovoUtenteAsync();
        var animali = await client.CreaCategoriaAsync("Animali");

        var risposta = await client.Http.DeleteAsync($"{client.Categorie}/{animali.Id}");

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.Http.GetAsync($"{client.Categorie}/{animali.Id}")).StatusCode);
    }

    [Fact]
    public async Task Categoria_di_sistema_non_si_elimina_ne_cambia_tipo_ma_si_rinomina()
    {
        var client = await NuovoUtenteAsync();
        var utenze = (await client.CategorieAsync()).Single(c => c.Nome == "Utenze");

        var elimina = await client.Http.DeleteAsync($"{client.Categorie}/{utenze.Id}");
        var cambiaTipo = await client.PutAsync($"{client.Categorie}/{utenze.Id}", new CategoriaRichiesta("Utenze", TipoMovimento.Entrata));
        var disattiva = await client.PutAsync($"{client.Categorie}/{utenze.Id}", new CategoriaRichiesta("Utenze", TipoMovimento.Uscita, Attiva: false));
        var rinomina = await client.PutAsync($"{client.Categorie}/{utenze.Id}", new CategoriaRichiesta("Bollette", TipoMovimento.Uscita));

        Assert.Equal(HttpStatusCode.Conflict, elimina.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, cambiaTipo.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, disattiva.StatusCode);
        Assert.Equal(HttpStatusCode.OK, rinomina.StatusCode);
        var dopo = (await rinomina.Content.ReadFromJsonAsync<CategoriaDto>(ClientAnagrafiche.Json))!;
        Assert.Equal("Bollette", dopo.Nome);
        Assert.Equal(TipoMovimento.Uscita, dopo.Tipo);
        Assert.True(dopo.DiSistema);
    }

    [Fact]
    public async Task Riordino_cambia_l_ordine_dell_elenco()
    {
        var client = await NuovoUtenteAsync();
        var entrate = await client.CategorieAsync("?tipo=Entrata");
        var invertite = entrate.AsEnumerable().Reverse().Select((c, i) => new VoceOrdine(c.Id, (short)i)).ToList();

        var risposta = await client.PutAsync($"{client.Categorie}/ordine", invertite);

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        var dopo = await client.CategorieAsync("?tipo=Entrata");
        Assert.Equal(entrate.Select(c => c.Id).Reverse(), dopo.Select(c => c.Id));
    }

    [Fact]
    public async Task Categorie_condivise_tra_i_membri_dell_abitazione()
    {
        var anna = await NuovoUtenteAsync();
        var mario = await NuovoUtenteAsync();
        await ConDbAsync(async db =>
        {
            db.MembriAbitazione.Add(new MembroAbitazione { AbitazioneId = anna.AbitazioneId, UtenteId = mario.UtenteId, Ruolo = RuoloAbitazione.Membro });
            return await db.SaveChangesAsync();
        });
        var creata = await anna.CreaCategoriaAsync("Animali");

        var vista = await mario.Http.GetFromJsonAsync<CategoriaDto>($"{anna.Categorie}/{creata.Id}", ClientAnagrafiche.Json);

        Assert.Equal("Animali", vista!.Nome);
    }
}
