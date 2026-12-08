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

    // ── Soglie di spesa ──────────────────────────────────────────────────────────

    private static readonly SogliaSpesaRichiesta Mensile300 = new(PeriodoSoglia.Mensile, 300m, 80);
    private static readonly SogliaSpesaRichiesta Mensile400 = new(PeriodoSoglia.Mensile, 400m, 100);
    private static readonly SogliaSpesaRichiesta Annuale3000 = new(PeriodoSoglia.Annuale, 3000m, 90);

    private static CategoriaRichiesta Richiesta(
        CategoriaDto c, List<SogliaSpesaRichiesta>? soglie = null, int? modalita = null, TipoMovimento? tipo = null,
        int? fornitore = null, string? colore = null, bool importoNascosto = false) =>
        new(c.Nome, tipo ?? c.Tipo, c.Icona, colore ?? c.Colore, ModalitaPagamentoId: modalita, Soglie: soglie, FornitoreId: fornitore,
            ImportoNascosto: importoNascosto);

    private static async Task<CategoriaDto> LeggiAsync(HttpResponseMessage risposta) =>
        (await risposta.Content.ReadFromJsonAsync<CategoriaDto>(ClientAnagrafiche.Json))!;

    private static async Task<CategoriaDto> SpesaAlimentareAsync(ClientAnagrafiche client) =>
        (await client.CategorieAsync()).Single(c => c.Nome == "Spesa alimentare");

    [Fact]
    public async Task Definizione_soglie_le_salva_con_Id_e_la_lettura_le_restituisce()
    {
        var client = await NuovoUtenteAsync();
        var spesa = await SpesaAlimentareAsync(client);
        Assert.Empty(spesa.Soglie);

        var risposta = await client.PutAsync($"{client.Categorie}/{spesa.Id}", Richiesta(spesa, [Mensile300, Mensile400, Annuale3000]));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var salvata = await LeggiAsync(risposta);
        Assert.Equal(3, salvata.Soglie.Count);
        Assert.All(salvata.Soglie, s => Assert.True(s.Id > 0));
        Assert.Equal(3, salvata.Soglie.Select(s => s.Id).Distinct().Count());

        var letta = await client.Http.GetFromJsonAsync<CategoriaDto>($"{client.Categorie}/{spesa.Id}", ClientAnagrafiche.Json);
        Assert.Equal(
            [(PeriodoSoglia.Mensile, 300m, (short)80), (PeriodoSoglia.Mensile, 400m, (short)100), (PeriodoSoglia.Annuale, 3000m, (short)90)],
            letta!.Soglie.Select(s => (s.Periodo, s.Importo, s.PercentualeAvviso)));
        Assert.Equal(3, (await SpesaAlimentareAsync(client)).Soglie.Count);
    }

    [Fact]
    public async Task Creazione_con_soglie()
    {
        var client = await NuovoUtenteAsync();

        var risposta = await client.PostAsync(client.Categorie, new CategoriaRichiesta("Animali", TipoMovimento.Uscita, Soglie: [Mensile300]));

        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        var creata = await LeggiAsync(risposta);
        Assert.Equal(300m, Assert.Single(creata.Soglie).Importo);
    }

    [Fact]
    public async Task Modifica_aggiorna_per_Id_crea_le_nuove_ed_elimina_le_mancanti()
    {
        var client = await NuovoUtenteAsync();
        var spesa = await SpesaAlimentareAsync(client);
        var prima = await LeggiAsync(await client.PutAsync($"{client.Categorie}/{spesa.Id}", Richiesta(spesa, [Mensile300, Annuale3000])));
        var mensile = prima.Soglie.Single(s => s.Periodo == PeriodoSoglia.Mensile);

        var risposta = await client.PutAsync($"{client.Categorie}/{spesa.Id}", Richiesta(spesa,
            [new SogliaSpesaRichiesta(PeriodoSoglia.Mensile, 350m, 75, mensile.Id), Mensile400]));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var dopo = await LeggiAsync(risposta);
        Assert.Equal(2, dopo.Soglie.Count);
        var aggiornata = dopo.Soglie.Single(s => s.Id == mensile.Id);
        Assert.Equal((350m, (short)75), (aggiornata.Importo, aggiornata.PercentualeAvviso));
        Assert.Contains(dopo.Soglie, s => s.Id != mensile.Id && s.Importo == 400m);
        Assert.DoesNotContain(dopo.Soglie, s => s.Periodo == PeriodoSoglia.Annuale);
    }

    [Fact]
    public async Task Soglie_nulle_in_modifica_restano_invariate()
    {
        var client = await NuovoUtenteAsync();
        var spesa = await SpesaAlimentareAsync(client);
        await client.PutAsync($"{client.Categorie}/{spesa.Id}", Richiesta(spesa, [Mensile300]));

        var risposta = await client.PutAsync($"{client.Categorie}/{spesa.Id}", new CategoriaRichiesta("Spesa", TipoMovimento.Uscita));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.Single((await LeggiAsync(risposta)).Soglie);
    }

    [Fact]
    public async Task Rimozione_di_tutte_le_soglie_con_elenco_vuoto()
    {
        var client = await NuovoUtenteAsync();
        var spesa = await SpesaAlimentareAsync(client);
        await client.PutAsync($"{client.Categorie}/{spesa.Id}", Richiesta(spesa, [Mensile300, Annuale3000]));

        var risposta = await client.PutAsync($"{client.Categorie}/{spesa.Id}", Richiesta(spesa, []));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.Empty((await LeggiAsync(risposta)).Soglie);
        Assert.Empty((await SpesaAlimentareAsync(client)).Soglie);
    }

    [Fact]
    public async Task Piu_di_quattro_soglie_risponde_400_e_non_modifica_le_esistenti()
    {
        var client = await NuovoUtenteAsync();
        var spesa = await SpesaAlimentareAsync(client);
        await client.PutAsync($"{client.Categorie}/{spesa.Id}", Richiesta(spesa, [Mensile300]));

        var risposta = await client.PutAsync($"{client.Categorie}/{spesa.Id}",
            Richiesta(spesa, [Mensile300, Mensile400, Annuale3000, Mensile300, Mensile400]));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        Assert.Equal(300m, Assert.Single((await SpesaAlimentareAsync(client)).Soglie).Importo);
    }

    [Theory]
    [InlineData(0, 80)]
    [InlineData(-10, 80)]
    [InlineData(300.123, 80)]
    [InlineData(300, 0)]
    [InlineData(300, 120)]
    public async Task Soglia_con_valori_non_validi_risponde_400_indicando_la_soglia(double importo, short percentuale)
    {
        var client = await NuovoUtenteAsync();
        var spesa = await SpesaAlimentareAsync(client);

        var risposta = await client.PutAsync($"{client.Categorie}/{spesa.Id}",
            Richiesta(spesa, [Mensile300, new SogliaSpesaRichiesta(PeriodoSoglia.Annuale, (decimal)importo, percentuale)]));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        Assert.Equal("application/problem+json", risposta.Content.Headers.ContentType?.MediaType);
        var problema = await risposta.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ValidationProblemDetails>();
        Assert.Contains(problema!.Errors.Keys, k => k.StartsWith("soglie[1]."));
    }

    [Fact]
    public async Task Soglia_su_categoria_di_entrata_risponde_400()
    {
        var client = await NuovoUtenteAsync();
        var stipendio = (await client.CategorieAsync()).Single(c => c.Nome == "Stipendio");

        var modifica = await client.PutAsync($"{client.Categorie}/{stipendio.Id}", Richiesta(stipendio, [Mensile300]));
        var crea = await client.PostAsync(client.Categorie, new CategoriaRichiesta("Regali", TipoMovimento.Entrata, Soglie: [Mensile300]));

        Assert.Equal(HttpStatusCode.BadRequest, modifica.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, crea.StatusCode);
    }

    [Fact]
    public async Task Cambio_tipo_in_entrata_con_soglie_risponde_400_con_elenco_vuoto_e_accettato()
    {
        var client = await NuovoUtenteAsync();
        var animali = await LeggiAsync(await client.PostAsync(client.Categorie,
            new CategoriaRichiesta("Animali", TipoMovimento.Uscita, Soglie: [Mensile300])));
        var url = $"{client.Categorie}/{animali.Id}";
        var soglieAttuali = animali.Soglie.Select(s => new SogliaSpesaRichiesta(s.Periodo, s.Importo, s.PercentualeAvviso, s.Id)).ToList();

        var conSoglie = await client.PutAsync(url, Richiesta(animali, soglieAttuali, tipo: TipoMovimento.Entrata));
        var senzaCampo = await client.PutAsync(url, Richiesta(animali, null, tipo: TipoMovimento.Entrata));
        var vuoto = await client.PutAsync(url, Richiesta(animali, [], tipo: TipoMovimento.Entrata));

        Assert.Equal(HttpStatusCode.BadRequest, conSoglie.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, senzaCampo.StatusCode);
        Assert.Equal(HttpStatusCode.OK, vuoto.StatusCode);
        var dopo = await LeggiAsync(vuoto);
        Assert.Equal(TipoMovimento.Entrata, dopo.Tipo);
        Assert.Empty(dopo.Soglie);
    }

    [Fact]
    public async Task Id_di_soglia_estraneo_alla_categoria_risponde_400()
    {
        var client = await NuovoUtenteAsync();
        var spesa = await SpesaAlimentareAsync(client);
        var animali = await LeggiAsync(await client.PostAsync(client.Categorie,
            new CategoriaRichiesta("Animali", TipoMovimento.Uscita, Soglie: [Mensile300])));
        var altrui = animali.Soglie[0].Id;

        var risposta = await client.PutAsync($"{client.Categorie}/{spesa.Id}",
            Richiesta(spesa, [new SogliaSpesaRichiesta(PeriodoSoglia.Mensile, 100m, 80, altrui)]));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        Assert.Equal(300m, Assert.Single((await client.CategorieAsync()).Single(c => c.Id == animali.Id).Soglie).Importo);
    }

    // ── Modalità abituale ────────────────────────────────────────────────────────

    [Fact]
    public async Task Associazione_modalita_restituisce_Id_e_nome()
    {
        var client = await NuovoUtenteAsync();
        var spesa = await SpesaAlimentareAsync(client);
        var bancomat = await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Bancomat", TipoModalita.Carta));

        var risposta = await client.PutAsync($"{client.Categorie}/{spesa.Id}", Richiesta(spesa, modalita: bancomat.Id));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var dopo = await LeggiAsync(risposta);
        Assert.Equal(bancomat.Id, dopo.ModalitaPagamentoId);
        Assert.Equal("Bancomat", dopo.ModalitaPagamentoNome);
        Assert.Equal("Bancomat", (await SpesaAlimentareAsync(client)).ModalitaPagamentoNome);
    }

    [Fact]
    public async Task Rimozione_modalita_salvando_senza_modalita()
    {
        var client = await NuovoUtenteAsync();
        var spesa = await SpesaAlimentareAsync(client);
        var contanti = (await client.ModalitaAsync()).Single(m => m.Nome == "Contanti");
        await client.PutAsync($"{client.Categorie}/{spesa.Id}", Richiesta(spesa, modalita: contanti.Id));

        var risposta = await client.PutAsync($"{client.Categorie}/{spesa.Id}", Richiesta(spesa, modalita: null));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var dopo = await LeggiAsync(risposta);
        Assert.Null(dopo.ModalitaPagamentoId);
        Assert.Null(dopo.ModalitaPagamentoNome);
    }

    [Fact]
    public async Task Modalita_disattivata_non_si_associa_ex_novo_ma_resta_se_gia_associata()
    {
        var client = await NuovoUtenteAsync();
        var spesa = await SpesaAlimentareAsync(client);
        var animali = await client.CreaCategoriaAsync("Animali");
        var bancomat = await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Bancomat", TipoModalita.Carta));
        await client.PutAsync($"{client.Categorie}/{spesa.Id}", Richiesta(spesa, modalita: bancomat.Id));
        var disattiva = await client.PutAsync($"{client.Modalita}/{bancomat.Id}",
            new ModalitaPagamentoRichiesta("Bancomat", TipoModalita.Carta, Attiva: false));
        Assert.Equal(HttpStatusCode.OK, disattiva.StatusCode);

        var exNovo = await client.PutAsync($"{client.Categorie}/{animali.Id}", Richiesta(animali, modalita: bancomat.Id));
        var giaAssociata = await client.PutAsync($"{client.Categorie}/{spesa.Id}", Richiesta(spesa, modalita: bancomat.Id));

        Assert.Equal(HttpStatusCode.BadRequest, exNovo.StatusCode);
        var problema = await exNovo.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ValidationProblemDetails>();
        Assert.Contains("modalitaPagamentoId", problema!.Errors.Keys);
        Assert.Equal(HttpStatusCode.OK, giaAssociata.StatusCode);
    }

    [Fact]
    public async Task Categoria_di_sistema_accetta_la_modalita_abituale()
    {
        var client = await NuovoUtenteAsync();
        var utenze = (await client.CategorieAsync()).Single(c => c.Nome == "Utenze");
        var conto = (await client.ModalitaAsync()).Single(m => m.Nome == "Conto corrente");

        var risposta = await client.PutAsync($"{client.Categorie}/{utenze.Id}", Richiesta(utenze, modalita: conto.Id));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var dopo = await LeggiAsync(risposta);
        Assert.Equal(conto.Id, dopo.ModalitaPagamentoId);
        Assert.True(dopo.DiSistema);
    }

    // categorie — Fornitore abituale della categoria.
    [Fact]
    public async Task Associazione_fornitore_abituale()
    {
        var client = await NuovoUtenteAsync();
        var spesa = await SpesaAlimentareAsync(client);
        var esselunga = await client.CreaFornitoreAsync("Esselunga");

        var risposta = await client.PutAsync($"{client.Categorie}/{spesa.Id}", Richiesta(spesa, fornitore: esselunga.Id));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var dopo = await LeggiAsync(risposta);
        Assert.Equal((esselunga.Id, "Esselunga"), (dopo.FornitoreId, dopo.FornitoreNome));
        Assert.Equal("Esselunga", (await SpesaAlimentareAsync(client)).FornitoreNome);
    }

    [Fact]
    public async Task Creazione_con_fornitore_abituale()
    {
        var client = await NuovoUtenteAsync();
        var fitClub = await client.CreaFornitoreAsync("FitClub");

        var risposta = await client.PostAsync(client.Categorie, new CategoriaRichiesta("Palestra", TipoMovimento.Uscita, FornitoreId: fitClub.Id));

        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        Assert.Equal("FitClub", (await LeggiAsync(risposta)).FornitoreNome);
    }

    [Fact]
    public async Task Rimozione_fornitore_abituale()
    {
        var client = await NuovoUtenteAsync();
        var spesa = await SpesaAlimentareAsync(client);
        var esselunga = await client.CreaFornitoreAsync("Esselunga");
        await client.PutAsync($"{client.Categorie}/{spesa.Id}", Richiesta(spesa, fornitore: esselunga.Id));

        var risposta = await client.PutAsync($"{client.Categorie}/{spesa.Id}", Richiesta(spesa));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var dopo = await LeggiAsync(risposta);
        Assert.Null(dopo.FornitoreId);
        Assert.Null(dopo.FornitoreNome);
    }

    [Fact]
    public async Task Fornitore_disattivato_non_si_associa_ex_novo_ma_resta_se_gia_associato()
    {
        var client = await NuovoUtenteAsync();
        var spesa = await SpesaAlimentareAsync(client);
        var svago = (await client.CategorieAsync()).Single(c => c.Nome == "Svago");
        var esselunga = await client.CreaFornitoreAsync("Esselunga");
        await client.PutAsync($"{client.Categorie}/{spesa.Id}", Richiesta(spesa, fornitore: esselunga.Id));
        // Usato dalla categoria: l'eliminazione lo disattiva.
        await client.EliminaFornitoreAsync(esselunga.Id);

        var exNovo = await client.PutAsync($"{client.Categorie}/{svago.Id}", Richiesta(svago, fornitore: esselunga.Id));
        var giaAssociato = await client.PutAsync($"{client.Categorie}/{spesa.Id}", Richiesta(spesa, fornitore: esselunga.Id, colore: "#123456"));

        Assert.Equal(HttpStatusCode.BadRequest, exNovo.StatusCode);
        var problema = await exNovo.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ValidationProblemDetails>();
        Assert.Contains("fornitoreId", problema!.Errors.Keys);
        Assert.Equal(HttpStatusCode.OK, giaAssociato.StatusCode);
        var dopo = await LeggiAsync(giaAssociato);
        Assert.Equal(("#123456", esselunga.Id), (dopo.Colore, dopo.FornitoreId));
    }

    [Fact]
    public async Task Fornitore_di_un_altra_abitazione_risponde_400_e_non_salva_nulla()
    {
        var milano = await NuovoUtenteAsync();
        var mare = await NuovoUtenteAsync();
        var spesa = await SpesaAlimentareAsync(milano);
        var bagni = await mare.CreaFornitoreAsync("Bagni Aurora");

        var modifica = await milano.PutAsync($"{milano.Categorie}/{spesa.Id}", Richiesta(spesa, fornitore: bagni.Id));
        var crea = await milano.PostAsync(milano.Categorie, new CategoriaRichiesta("Mare", TipoMovimento.Uscita, FornitoreId: bagni.Id));

        Assert.Equal(HttpStatusCode.BadRequest, modifica.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, crea.StatusCode);
        Assert.Null((await SpesaAlimentareAsync(milano)).FornitoreId);
        Assert.DoesNotContain(await milano.CategorieAsync(), c => c.Nome == "Mare");
    }

    [Fact]
    public async Task Categoria_di_sistema_accetta_il_fornitore_abituale()
    {
        var client = await NuovoUtenteAsync();
        var utenze = (await client.CategorieAsync()).Single(c => c.Nome == "Utenze");
        var energiaX = await client.CreaFornitoreAsync("EnergiaX");

        var risposta = await client.PutAsync($"{client.Categorie}/{utenze.Id}", Richiesta(utenze, fornitore: energiaX.Id));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.Equal(energiaX.Id, (await LeggiAsync(risposta)).FornitoreId);
    }

    // ── Importo nascosto nell'elenco ─────────────────────────────────────────────

    private static async Task<CategoriaDto> StipendioAsync(ClientAnagrafiche client) =>
        (await client.CategorieAsync()).Single(c => c.Nome == "Stipendio");

    // categorie — Importo nascosto nell'elenco, scenario "Attivazione".
    [Fact]
    public async Task Attivazione_importo_nascosto_lo_salva_e_lo_restituisce()
    {
        var client = await NuovoUtenteAsync();
        var stipendio = await StipendioAsync(client);
        Assert.False(stipendio.ImportoNascosto);

        var risposta = await client.PutAsync($"{client.Categorie}/{stipendio.Id}", Richiesta(stipendio, importoNascosto: true));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.True((await LeggiAsync(risposta)).ImportoNascosto);
        Assert.True((await StipendioAsync(client)).ImportoNascosto);
    }

    // categorie — Importo nascosto nell'elenco, scenario "Disattivazione".
    [Fact]
    public async Task Disattivazione_importo_nascosto()
    {
        var client = await NuovoUtenteAsync();
        var stipendio = await StipendioAsync(client);
        await client.PutAsync($"{client.Categorie}/{stipendio.Id}", Richiesta(stipendio, importoNascosto: true));

        var risposta = await client.PutAsync($"{client.Categorie}/{stipendio.Id}", Richiesta(stipendio, importoNascosto: false));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.False((await LeggiAsync(risposta)).ImportoNascosto);
        Assert.False((await StipendioAsync(client)).ImportoNascosto);
    }

    // categorie — Importo nascosto nell'elenco, scenario "Richiesta senza il campo".
    [Fact]
    public async Task Richiesta_senza_il_campo_salva_importo_non_nascosto()
    {
        var client = await NuovoUtenteAsync();
        var regali = await LeggiAsync(await client.PostAsync(client.Categorie,
            new CategoriaRichiesta("Regali", TipoMovimento.Uscita, ImportoNascosto: true)));
        Assert.True(regali.ImportoNascosto);

        var crea = await client.PostAsync(client.Categorie, new { nome = "Animali", tipo = TipoMovimento.Uscita });
        var modifica = await client.PutAsync($"{client.Categorie}/{regali.Id}", new { nome = "Regali", tipo = TipoMovimento.Uscita });

        Assert.Equal(HttpStatusCode.Created, crea.StatusCode);
        Assert.False((await LeggiAsync(crea)).ImportoNascosto);
        Assert.Equal(HttpStatusCode.OK, modifica.StatusCode);
        Assert.False((await LeggiAsync(modifica)).ImportoNascosto);
    }

    // categorie — Importo nascosto nell'elenco, scenario "Categoria di sistema".
    [Fact]
    public async Task Categoria_di_sistema_accetta_importo_nascosto()
    {
        var client = await NuovoUtenteAsync();
        var utenze = (await client.CategorieAsync()).Single(c => c.Nome == "Utenze");

        var risposta = await client.PutAsync($"{client.Categorie}/{utenze.Id}", Richiesta(utenze, importoNascosto: true));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var dopo = await LeggiAsync(risposta);
        Assert.True(dopo.ImportoNascosto);
        Assert.True(dopo.DiSistema);
    }

    // categorie — Importo nascosto nell'elenco, scenario "Categoria di un'altra abitazione".
    [Fact]
    public async Task Importo_nascosto_su_categoria_di_un_altra_abitazione_risponde_404_e_non_salva_nulla()
    {
        var mare = await NuovoUtenteAsync();
        var estraneo = await NuovoUtenteAsync();
        var stipendio = await StipendioAsync(mare);

        var risposta = await estraneo.PutAsync($"{mare.Categorie}/{stipendio.Id}", Richiesta(stipendio, importoNascosto: true));

        Assert.Equal(HttpStatusCode.NotFound, risposta.StatusCode);
        Assert.False((await StipendioAsync(mare)).ImportoNascosto);
    }
}
