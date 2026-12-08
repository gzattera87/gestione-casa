using System.Net;
using System.Net.Http.Json;
using Casa.Api.Anagrafiche;
using Casa.Api.Movimenti;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Soglie;
using Microsoft.AspNetCore.Mvc;

namespace Casa.Tests.Movimenti;

public sealed class MovimentiTests(DatabaseFixture database) : MovimentiTestBase(database)
{
    [Fact]
    public async Task Registrazione_uscita_compare_nel_mese_con_l_autore()
    {
        var casa = await NuovaCasaAsync("Anna");

        var risposta = await casa.PostAsync(new MovimentoRichiesta(
            TipoMovimento.Uscita, Gennaio10, 45.30m, casa.Categoria("Spesa alimentare"), casa.Contanti, Descrizione: "  Spesa  "));

        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        var creato = (await risposta.Content.ReadFromJsonAsync<MovimentoDto>(ClientAnagrafiche.Json))!;
        Assert.True(creato.Id > 0);
        Assert.Equal($"{casa.Movimenti}/{creato.Id}", risposta.Headers.Location?.ToString());
        Assert.Equal(casa.Client.UtenteId, creato.CreatoDaUtenteId);
        Assert.Equal("Anna", creato.CreatoDaNome);
        Assert.Equal("Spesa alimentare", creato.CategoriaNome);
        Assert.Equal("Contanti", creato.ModalitaNome);
        Assert.Equal("Spesa", creato.Descrizione);

        var gennaio = await casa.MeseAsync(2027, 1);
        Assert.Equal(creato.Id, Assert.Single(gennaio.Movimenti).Id);
        Assert.Empty((await casa.MeseAsync(2027, 2)).Movimenti);
    }

    // 4.1 — Validazioni importo e coerenza tipo/categoria → 400
    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("10.123")]
    public async Task Importo_non_valido_risponde_400_sul_campo_importo(string importo)
    {
        var casa = await NuovaCasaAsync();

        var risposta = await casa.PostAsync(new MovimentoRichiesta(
            TipoMovimento.Uscita, Gennaio10, decimal.Parse(importo, System.Globalization.CultureInfo.InvariantCulture),
            casa.Categoria("Casa"), casa.Conto));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        var problema = await risposta.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("importo", problema!.Errors.Keys);
    }

    [Fact]
    public async Task Uscita_con_categoria_di_entrata_risponde_400()
    {
        var casa = await NuovaCasaAsync();

        var risposta = await casa.PostAsync(new MovimentoRichiesta(TipoMovimento.Uscita, Gennaio10, 10m, casa.Categoria("Stipendio"), casa.Conto));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        var problema = await risposta.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("categoriaId", problema!.Errors.Keys);
    }

    [Fact]
    public async Task Entrata_senza_categoria_risponde_400()
    {
        var casa = await NuovaCasaAsync();

        var risposta = await casa.PostAsync(new MovimentoRichiesta(TipoMovimento.Entrata, Gennaio10, 10m, null, casa.Conto));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Giroconto_con_categoria_o_con_origine_uguale_a_destinazione_risponde_400()
    {
        var casa = await NuovaCasaAsync();

        var conCategoria = await casa.PostAsync(new MovimentoRichiesta(TipoMovimento.Giroconto, Gennaio10, 10m, casa.Categoria("Casa"), casa.Conto, casa.Contanti));
        var stessa = await casa.PostAsync(new MovimentoRichiesta(TipoMovimento.Giroconto, Gennaio10, 10m, null, casa.Conto, casa.Conto));
        var senzaDestinazione = await casa.PostAsync(new MovimentoRichiesta(TipoMovimento.Giroconto, Gennaio10, 10m, null, casa.Conto));

        Assert.Equal(HttpStatusCode.BadRequest, conCategoria.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, stessa.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, senzaDestinazione.StatusCode);
    }

    [Fact]
    public async Task Anagrafiche_disattivate_rispondono_400_ma_restano_su_movimenti_esistenti()
    {
        var casa = await NuovaCasaAsync();
        var movimento = await casa.UscitaAsync(20m, Gennaio10, "Svago");
        // Usata: l'eliminazione la disattiva.
        await casa.Client.Http.DeleteAsync($"{casa.Client.Categorie}/{casa.Categoria("Svago")}");

        var nuovo = await casa.PostAsync(new MovimentoRichiesta(TipoMovimento.Uscita, Gennaio10, 5m, casa.Categoria("Svago"), casa.Conto));
        var modificaEsistente = await casa.Client.PutAsync($"{casa.Movimenti}/{movimento.Id}",
            new MovimentoRichiesta(TipoMovimento.Uscita, Gennaio10, 25m, casa.Categoria("Svago"), casa.Conto));

        Assert.Equal(HttpStatusCode.BadRequest, nuovo.StatusCode);
        Assert.Equal(HttpStatusCode.OK, modificaEsistente.StatusCode);
        Assert.Equal("Svago", (await casa.MeseAsync(2027, 1)).Movimenti.Single().CategoriaNome);
    }

    [Fact]
    public async Task Modifica_importo_aggiorna_ModificatoIl()
    {
        var casa = await NuovaCasaAsync();
        var movimento = await casa.UscitaAsync(45.30m, Gennaio10);

        var risposta = await casa.Client.PutAsync($"{casa.Movimenti}/{movimento.Id}",
            new MovimentoRichiesta(TipoMovimento.Uscita, Gennaio10, 47.30m, casa.Categoria("Spesa alimentare"), casa.Conto));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var dopo = (await risposta.Content.ReadFromJsonAsync<MovimentoDto>(ClientAnagrafiche.Json))!;
        Assert.Equal(47.30m, dopo.Importo);
        Assert.True(dopo.ModificatoIl > movimento.ModificatoIl);
        Assert.Equal(movimento.CreatoIl, dopo.CreatoIl);
    }

    [Fact]
    public async Task Eliminazione_toglie_il_movimento_dai_totali()
    {
        var casa = await NuovaCasaAsync();
        var movimento = await casa.UscitaAsync(30m, Gennaio10);
        await casa.UscitaAsync(12m, Gennaio10);

        var risposta = await casa.Client.Http.DeleteAsync($"{casa.Movimenti}/{movimento.Id}");

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.Equal(12m, (await casa.MeseAsync(2027, 1)).TotaleUscite);
        Assert.Equal(HttpStatusCode.NotFound, (await casa.Client.Http.DeleteAsync($"{casa.Movimenti}/{movimento.Id}")).StatusCode);
    }

    [Fact]
    public async Task Elenco_ordinato_per_data_decrescente_con_totali()
    {
        var casa = await NuovaCasaAsync();
        await casa.UscitaAsync(10m, new DateOnly(2027, 1, 3));
        await casa.EntrataAsync(1500m, new DateOnly(2027, 1, 27));
        await casa.UscitaAsync(20.50m, new DateOnly(2027, 1, 15));

        var gennaio = await casa.MeseAsync(2027, 1);

        Assert.Equal([27, 15, 3], gennaio.Movimenti.Select(m => m.Data.Day));
        Assert.Equal(1500m, gennaio.TotaleEntrate);
        Assert.Equal(30.50m, gennaio.TotaleUscite);
        Assert.Equal(1469.50m, gennaio.Saldo);
    }

    [Fact]
    public async Task Filtri_per_modalita_e_testo_senza_maiuscole_con_totali_filtrati()
    {
        var casa = await NuovaCasaAsync();
        var satispay = await casa.Client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Satispay", TipoModalita.PortafoglioDigitale));
        await casa.UscitaAsync(18m, Gennaio10, "Svago", satispay.Id, "Pizza da Gino");
        await casa.UscitaAsync(7m, Gennaio10, "Svago", satispay.Id, "Cinema");
        await casa.UscitaAsync(25m, Gennaio10, "Svago", casa.Conto, "pizza al taglio");
        await casa.UscitaAsync(3m, Gennaio10, "Svago", satispay.Id, "100% sconto");

        var filtrati = await casa.MeseAsync(2027, 1, $"&modalitaId={satispay.Id}&testo=PIZZA");
        var percento = await casa.MeseAsync(2027, 1, "&testo=%25");

        Assert.Equal("Pizza da Gino", Assert.Single(filtrati.Movimenti).Descrizione);
        Assert.Equal(18m, filtrati.TotaleUscite);
        Assert.Equal("100% sconto", Assert.Single(percento.Movimenti).Descrizione);
    }

    [Fact]
    public async Task Mese_non_valido_risponde_400()
    {
        var casa = await NuovaCasaAsync();

        var risposta = await casa.Client.Http.GetAsync($"{casa.Movimenti}?anno=2027&mese=13");

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    // 4.2 — Giroconto non incide su totali entrate/uscite
    [Fact]
    public async Task Giroconto_sposta_il_saldo_senza_toccare_entrate_e_uscite()
    {
        var casa = await NuovaCasaAsync();
        await casa.EntrataAsync(1000m, Gennaio10);
        await casa.UscitaAsync(50m, Gennaio10);
        var prima = await casa.MeseAsync(2027, 1);

        await casa.GirocontoAsync(100m, Gennaio10, casa.Conto, casa.Contanti);

        var dopo = await casa.MeseAsync(2027, 1);
        Assert.Equal(3, dopo.Movimenti.Count);
        Assert.Equal(prima.TotaleEntrate, dopo.TotaleEntrate);
        Assert.Equal(prima.TotaleUscite, dopo.TotaleUscite);
        Assert.Equal(prima.Saldo, dopo.Saldo);

        var saldi = await casa.SaldiAsync();
        Assert.Equal(850m, saldi.Modalita.Single(m => m.Id == casa.Conto).Saldo);
        Assert.Equal(100m, saldi.Modalita.Single(m => m.Id == casa.Contanti).Saldo);
        Assert.Equal(950m, saldi.Totale);
    }

    // 4.3 — Calcolo saldo con saldo iniziale e movimenti anteriori esclusi
    [Fact]
    public async Task Saldo_con_saldo_iniziale_esclude_i_movimenti_anteriori()
    {
        var casa = await NuovaCasaAsync();
        var conto = casa.Modalita.Single(m => m.Id == casa.Conto);
        var aggiorna = await casa.Client.PutAsync($"{casa.Client.Modalita}/{conto.Id}",
            new ModalitaPagamentoRichiesta(conto.Nome, conto.Tipo, SaldoIniziale: 1000m, DataSaldoIniziale: new DateOnly(2027, 1, 1)));
        aggiorna.EnsureSuccessStatusCode();

        await casa.EntrataAsync(2000m, new DateOnly(2027, 1, 1));
        await casa.UscitaAsync(300m, Gennaio10);
        await casa.GirocontoAsync(100m, Gennaio10, casa.Conto, casa.Contanti);
        await casa.UscitaAsync(999m, new DateOnly(2026, 12, 31)); // anteriore: esclusa

        var saldi = await casa.SaldiAsync();

        Assert.Equal(2600m, saldi.Modalita.Single(m => m.Id == casa.Conto).Saldo);
    }

    [Fact]
    public async Task Saldi_elencano_solo_le_modalita_attive()
    {
        var casa = await NuovaCasaAsync();
        await casa.Client.PutAsync($"{casa.Client.Modalita}/{casa.Contanti}",
            new ModalitaPagamentoRichiesta("Contanti", TipoModalita.Contanti, Attiva: false));

        var saldi = await casa.SaldiAsync();

        Assert.Equal([casa.Conto], saldi.Modalita.Select(m => m.Id));
    }

    // ── Avvisi soglia ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Livello_di_avviso_raggiunto_il_movimento_e_salvato_e_la_risposta_contiene_l_avviso()
    {
        var casa = await NuovaCasaAsync();
        await casa.ImpostaSoglieAsync("Spesa alimentare", new SogliaSpesaRichiesta(PeriodoSoglia.Mensile, 300m, 80));
        var prima = await casa.UscitaAsync(200m, new DateOnly(2027, 3, 3));
        Assert.Empty(prima.AvvisiSoglia);

        var risposta = await casa.PostAsync(new MovimentoRichiesta(
            TipoMovimento.Uscita, new DateOnly(2027, 3, 20), 50m, casa.Categoria("Spesa alimentare"), casa.Conto));

        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        var salvato = (await risposta.Content.ReadFromJsonAsync<MovimentoDto>(ClientAnagrafiche.Json))!;
        var avviso = Assert.Single(salvato.AvvisiSoglia);
        Assert.Equal(("Spesa alimentare", PeriodoSoglia.Mensile), (avviso.CategoriaNome, avviso.Periodo));
        Assert.Equal((300m, 250m, 83), (avviso.ImportoSoglia, avviso.Speso, avviso.PercentualeRaggiunta));
        Assert.Equal(2, (await casa.MeseAsync(2027, 3)).Movimenti.Count);

        // Gli avvisi si calcolano solo in scrittura: l'elenco non li riporta.
        Assert.All((await casa.MeseAsync(2027, 3)).Movimenti, m => Assert.Empty(m.AvvisiSoglia));
    }

    [Fact]
    public async Task Modifica_di_un_uscita_restituisce_gli_avvisi_della_situazione_nuova()
    {
        var casa = await NuovaCasaAsync();
        await casa.ImpostaSoglieAsync("Spesa alimentare", new SogliaSpesaRichiesta(PeriodoSoglia.Mensile, 100m, 100));
        var movimento = await casa.UscitaAsync(60m, new DateOnly(2027, 3, 3), categoria: "Svago");

        var risposta = await casa.Client.PutAsync($"{casa.Movimenti}/{movimento.Id}", new MovimentoRichiesta(
            TipoMovimento.Uscita, new DateOnly(2027, 3, 3), 120m, casa.Categoria("Spesa alimentare"), casa.Conto));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var avviso = Assert.Single((await risposta.Content.ReadFromJsonAsync<MovimentoDto>(ClientAnagrafiche.Json))!.AvvisiSoglia);
        Assert.True(avviso.Superata);
        Assert.Equal(120m, avviso.Speso);
    }

    [Fact]
    public async Task Entrata_o_giroconto_non_restituiscono_avvisi_soglia()
    {
        var casa = await NuovaCasaAsync();
        await casa.ImpostaSoglieAsync("Spesa alimentare", new SogliaSpesaRichiesta(PeriodoSoglia.Mensile, 10m, 1));
        await casa.UscitaAsync(500m, new DateOnly(2027, 3, 3));

        var entrata = await casa.EntrataAsync(1000m, new DateOnly(2027, 3, 4));
        var giroconto = await casa.GirocontoAsync(100m, new DateOnly(2027, 3, 4), casa.Conto, casa.Contanti);

        Assert.Empty(entrata.AvvisiSoglia);
        Assert.Empty(giroconto.AvvisiSoglia);
    }

    // movimenti — Fornitore del movimento, elenco e filtro per fornitore.
    private static MovimentoRichiesta Spesa(CasaDiProva casa, decimal importo, int? fornitore, DateOnly? data = null) =>
        new(TipoMovimento.Uscita, data ?? Gennaio10, importo, casa.Categoria("Spesa alimentare"), casa.Conto, FornitoreId: fornitore);

    [Fact]
    public async Task Uscita_con_fornitore_lo_riporta_nel_movimento_e_nell_elenco()
    {
        var casa = await NuovaCasaAsync();
        var esselunga = await casa.Client.CreaFornitoreAsync("Esselunga");

        var risposta = await casa.PostAsync(Spesa(casa, 45.30m, esselunga.Id));

        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        var movimento = (await risposta.Content.ReadFromJsonAsync<MovimentoDto>(ClientAnagrafiche.Json))!;
        Assert.Equal((esselunga.Id, "Esselunga"), (movimento.FornitoreId, movimento.FornitoreNome));
        var nelMese = Assert.Single((await casa.MeseAsync(2027, 1)).Movimenti);
        Assert.Equal(("Spesa alimentare", "Esselunga"), (nelMese.CategoriaNome, nelMese.FornitoreNome));
    }

    [Fact]
    public async Task Uscita_senza_fornitore_e_accettata_come_prima()
    {
        var casa = await NuovaCasaAsync();

        var movimento = await casa.CreaAsync(Spesa(casa, 10m, fornitore: null));

        Assert.Null(movimento.FornitoreId);
        Assert.Null(movimento.FornitoreNome);
    }

    [Fact]
    public async Task Giroconto_con_fornitore_risponde_400_sul_campo_fornitoreId()
    {
        var casa = await NuovaCasaAsync();
        var esselunga = await casa.Client.CreaFornitoreAsync("Esselunga");

        var risposta = await casa.PostAsync(new MovimentoRichiesta(
            TipoMovimento.Giroconto, Gennaio10, 100m, null, casa.Conto, casa.Contanti, FornitoreId: esselunga.Id));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        var problema = await risposta.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("fornitoreId", problema!.Errors.Keys);
    }

    [Fact]
    public async Task Nuovo_movimento_con_fornitore_disattivato_risponde_400()
    {
        var casa = await NuovaCasaAsync();
        var esselunga = await casa.Client.CreaFornitoreAsync("Esselunga");
        await casa.CreaAsync(Spesa(casa, 10m, esselunga.Id));
        await casa.Client.EliminaFornitoreAsync(esselunga.Id);

        var risposta = await casa.PostAsync(Spesa(casa, 20m, esselunga.Id));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        var problema = await risposta.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("fornitoreId", problema!.Errors.Keys);
    }

    [Fact]
    public async Task Modifica_con_fornitore_disattivato_gia_indicato_e_accettata()
    {
        var casa = await NuovaCasaAsync();
        var esselunga = await casa.Client.CreaFornitoreAsync("Esselunga");
        var spesa = await casa.CreaAsync(Spesa(casa, 45.30m, esselunga.Id));
        await casa.Client.EliminaFornitoreAsync(esselunga.Id);

        var risposta = await casa.Client.PutAsync($"{casa.Movimenti}/{spesa.Id}", Spesa(casa, 47m, esselunga.Id));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var modificato = (await risposta.Content.ReadFromJsonAsync<MovimentoDto>(ClientAnagrafiche.Json))!;
        Assert.Equal((47m, esselunga.Id), (modificato.Importo, modificato.FornitoreId));
    }

    [Fact]
    public async Task Filtro_per_fornitore_con_totali_dei_soli_movimenti_filtrati()
    {
        var casa = await NuovaCasaAsync();
        var esselunga = await casa.Client.CreaFornitoreAsync("Esselunga");
        var lidl = await casa.Client.CreaFornitoreAsync("Lidl");
        await casa.CreaAsync(Spesa(casa, 45.30m, esselunga.Id));
        await casa.CreaAsync(Spesa(casa, 20m, esselunga.Id, new DateOnly(2027, 1, 20)));
        await casa.CreaAsync(Spesa(casa, 30m, lidl.Id));
        await casa.CreaAsync(Spesa(casa, 5m, fornitore: null));
        await casa.CreaAsync(Spesa(casa, 99m, esselunga.Id, new DateOnly(2027, 2, 1)));

        var mese = await casa.MeseAsync(2027, 1, $"&fornitoreId={esselunga.Id}");

        Assert.Equal([20m, 45.30m], mese.Movimenti.Select(m => m.Importo));
        Assert.All(mese.Movimenti, m => Assert.Equal(esselunga.Id, m.FornitoreId));
        Assert.Equal((0m, 65.30m, -65.30m), (mese.TotaleEntrate, mese.TotaleUscite, mese.Saldo));
    }

    // ── Importo nascosto del movimento ──────────────────────────────────────────

    /// <summary>Attiva o disattiva "Nascondi importo" sulla categoria indicata.</summary>
    private static async Task ImpostaImportoNascostoAsync(CasaDiProva casa, int categoriaId, string nome, TipoMovimento tipo, bool nascosto)
    {
        var risposta = await casa.Client.PutAsync($"{casa.Client.Categorie}/{categoriaId}",
            new CategoriaRichiesta(nome, tipo, ImportoNascosto: nascosto));
        risposta.EnsureSuccessStatusCode();
    }

    private static async Task<MovimentoDto> LeggiMovimentoAsync(CasaDiProva casa, int id) =>
        (await casa.Client.Http.GetFromJsonAsync<MovimentoDto>($"{casa.Movimenti}/{id}", ClientAnagrafiche.Json))!;

    // movimenti — Importo nascosto del movimento, scenari "Movimento di categoria nascosta" e
    // "Movimento di categoria non nascosta": elenco mensile, GET per id, POST e PUT.
    [Fact]
    public async Task Movimento_di_categoria_nascosta_ha_importo_nascosto_e_importo_intero()
    {
        var casa = await NuovaCasaAsync();
        await ImpostaImportoNascostoAsync(casa, casa.Categoria("Stipendio"), "Stipendio", TipoMovimento.Entrata, true);

        var creato = await casa.EntrataAsync(2100m, Gennaio10);
        var spesa = await casa.UscitaAsync(45.30m, Gennaio10);
        var modifica = await casa.Client.PutAsync($"{casa.Movimenti}/{creato.Id}",
            new MovimentoRichiesta(TipoMovimento.Entrata, Gennaio10, 2150m, casa.Categoria("Stipendio"), casa.Conto));
        var modificato = (await modifica.Content.ReadFromJsonAsync<MovimentoDto>(ClientAnagrafiche.Json))!;

        Assert.Equal((true, 2100m), (creato.ImportoNascosto, creato.Importo));
        Assert.Equal((true, 2150m), (modificato.ImportoNascosto, modificato.Importo));
        var letto = await LeggiMovimentoAsync(casa, creato.Id);
        Assert.Equal((true, 2150m), (letto.ImportoNascosto, letto.Importo));
        var mese = (await casa.MeseAsync(2027, 1)).Movimenti;
        Assert.Equal((true, 2150m), (mese.Single(m => m.Id == creato.Id).ImportoNascosto, mese.Single(m => m.Id == creato.Id).Importo));

        Assert.False(spesa.ImportoNascosto);
        Assert.False((await LeggiMovimentoAsync(casa, spesa.Id)).ImportoNascosto);
        Assert.False(mese.Single(m => m.Id == spesa.Id).ImportoNascosto);
    }

    // movimenti — Importo nascosto del movimento, scenario "Giroconto".
    [Fact]
    public async Task Giroconto_non_ha_mai_importo_nascosto()
    {
        var casa = await NuovaCasaAsync();
        await ImpostaImportoNascostoAsync(casa, casa.Categoria("Stipendio"), "Stipendio", TipoMovimento.Entrata, true);

        var giroconto = await casa.GirocontoAsync(100m, Gennaio10, casa.Conto, casa.Contanti);

        Assert.False(giroconto.ImportoNascosto);
        Assert.False((await LeggiMovimentoAsync(casa, giroconto.Id)).ImportoNascosto);
        Assert.False(Assert.Single((await casa.MeseAsync(2027, 1)).Movimenti).ImportoNascosto);
    }

    // movimenti — Importo nascosto del movimento, scenario "Cambio dell'impostazione della categoria".
    [Fact]
    public async Task Cambio_dell_impostazione_vale_anche_per_i_movimenti_gia_registrati()
    {
        var casa = await NuovaCasaAsync();
        var regali = await casa.Client.CreaCategoriaAsync("Regali");
        var dicembre = new DateOnly(2026, 12, 20);
        var prima = await casa.CreaAsync(new MovimentoRichiesta(TipoMovimento.Uscita, dicembre, 80m, regali.Id, casa.Conto));
        Assert.False(prima.ImportoNascosto);

        await ImpostaImportoNascostoAsync(casa, regali.Id, "Regali", TipoMovimento.Uscita, true);

        Assert.True(Assert.Single((await casa.MeseAsync(2026, 12)).Movimenti).ImportoNascosto);
        Assert.True((await LeggiMovimentoAsync(casa, prima.Id)).ImportoNascosto);

        await ImpostaImportoNascostoAsync(casa, regali.Id, "Regali", TipoMovimento.Uscita, false);

        Assert.False(Assert.Single((await casa.MeseAsync(2026, 12)).Movimenti).ImportoNascosto);
    }
}
