using System.Net;
using System.Net.Http.Json;
using Casa.Api.Anagrafiche;
using Casa.Api.Movimenti;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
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
}
