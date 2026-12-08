using System.Net;
using System.Net.Http.Json;
using Casa.Api.Abitazioni;
using Casa.Api.Ricorrenze;
using Casa.Api.Utenze;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Bollette;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.Ricorrenze;

// movimenti-ricorrenti / bollette / utenze — Ricorrenza collegata a un'utenza: validazione, bollette generate,
// idempotenza, eliminazione e isolamento.
public sealed class RicorrenzeUtenzaTests(DatabaseFixture database) : RicorrenzeTestBase(database)
{
    private static readonly DateOnly Febbraio1 = new(2027, 2, 1);
    private static readonly DateOnly Febbraio3 = new(2027, 2, 3);

    private static RicorrenzaRichiesta Internet(CasaDiProva casa, int utenzaId) =>
        new("Internet", TipoMovimento.Uscita, 29.90m, null, casa.Conto, FrequenzaRicorrenza.Mensile, 1, Febbraio1,
            UtenzaId: utenzaId);

    private static Task<UtenzaDto> FibraAsync(CasaDiProva casa, bool pagamentoAutomatico = false, int? fornitoreId = null) =>
        casa.CreaUtenzaAsync(new UtenzaRichiesta(
            "Fibra casa", TipoUtenza.Internet, fornitoreId, PagamentoAutomatico: pagamentoAutomatico));

    private static async Task ModificaUtenzaAsync(CasaDiProva casa, UtenzaDto utenza, bool? attiva = null, bool? pagamentoAutomatico = null) =>
        (await casa.Client.PutAsync($"{casa.Utenze()}/{utenza.Id}", new UtenzaRichiesta(
            utenza.Nome, utenza.Tipo, utenza.FornitoreId, utenza.CodiceFornitura, utenza.UnitaMisura,
            utenza.ModalitaPagamentoId, attiva, pagamentoAutomatico ?? utenza.PagamentoAutomatico)))
            .EnsureSuccessStatusCode();

    private Task<List<Bolletta>> BolletteDiAsync(int ricorrenzaId) =>
        ConDbAsync(db => db.Bollette.IgnoreQueryFilters().AsNoTracking()
            .Where(b => b.MovimentoRicorrenteId == ricorrenzaId)
            .OrderBy(b => b.DataOccorrenza)
            .ToListAsync());

    private Task<List<Movimento>> MovimentiDiAsync(int ricorrenzaId) =>
        ConDbAsync(db => db.Movimenti.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.MovimentoRicorrenteId == ricorrenzaId)
            .OrderBy(m => m.DataOccorrenza)
            .ToListAsync());

    private static async Task<ValidationProblemDetails> ProblemaAsync(HttpResponseMessage risposta)
    {
        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        return (await risposta.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
    }

    // --- 3.2 Validazione ---

    [Fact]
    public async Task Collegamento_di_Internet_riporta_l_utenza()
    {
        var casa = await NuovaCasaAsync();
        var fibra = await FibraAsync(casa);

        var internet = await casa.CreaRicorrenzaAsync(Internet(casa, fibra.Id));

        Assert.Equal((fibra.Id, "Fibra casa"), (internet.UtenzaId, internet.UtenzaNome));
        Assert.Null(internet.CategoriaId);
        Assert.Null(internet.FornitoreId);
    }

    [Theory]
    [InlineData(TipoMovimento.Entrata)]
    [InlineData(TipoMovimento.Giroconto)]
    public async Task Entrata_o_giroconto_collegati_rispondono_400_sul_campo_utenzaId(TipoMovimento tipo)
    {
        var casa = await NuovaCasaAsync();
        var fibra = await FibraAsync(casa);
        var richiesta = tipo == TipoMovimento.Entrata
            ? Internet(casa, fibra.Id) with { Tipo = tipo, CategoriaId = casa.Categoria("Stipendio") }
            : Internet(casa, fibra.Id) with { Tipo = tipo, ModalitaDestinazioneId = casa.Contanti };

        var problema = await ProblemaAsync(await casa.Client.PostAsync(casa.Ricorrenze(), richiesta));

        Assert.Contains("utenzaId", problema.Errors.Keys);
    }

    [Fact]
    public async Task Categoria_o_fornitore_indicati_insieme_all_utenza_rispondono_400()
    {
        var casa = await NuovaCasaAsync();
        var fibra = await FibraAsync(casa);
        var gestore = await casa.Client.CreaFornitoreAsync("FibraNet");

        var conCategoria = await ProblemaAsync(await casa.Client.PostAsync(
            casa.Ricorrenze(), Internet(casa, fibra.Id) with { CategoriaId = casa.Categoria("Casa") }));
        var conFornitore = await ProblemaAsync(await casa.Client.PostAsync(
            casa.Ricorrenze(), Internet(casa, fibra.Id) with { FornitoreId = gestore.Id }));

        Assert.Contains("categoriaId", conCategoria.Errors.Keys);
        Assert.Contains("fornitoreId", conFornitore.Errors.Keys);
    }

    [Fact]
    public async Task Utenza_disattivata_non_si_collega_a_una_nuova_ricorrenza()
    {
        var casa = await NuovaCasaAsync();
        var fibra = await FibraAsync(casa);
        await ModificaUtenzaAsync(casa, fibra, attiva: false);

        var problema = await ProblemaAsync(await casa.Client.PostAsync(casa.Ricorrenze(), Internet(casa, fibra.Id)));

        Assert.Contains("utenzaId", problema.Errors.Keys);
    }

    [Fact]
    public async Task Utenza_disattivata_gia_collegata_resta_accettata_in_modifica()
    {
        var casa = await NuovaCasaAsync();
        var fibra = await FibraAsync(casa);
        var internet = await casa.CreaRicorrenzaAsync(Internet(casa, fibra.Id));
        await ModificaUtenzaAsync(casa, fibra, attiva: false);

        var risposta = await casa.Client.PutAsync($"{casa.Ricorrenze()}/{internet.Id}", Internet(casa, fibra.Id) with { Importo = 31m });

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
    }

    [Fact]
    public async Task Utenza_di_un_altra_abitazione_risponde_400_e_non_salva_nulla()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        var fibraMare = await FibraAsync(mare);

        var problema = await ProblemaAsync(await milano.Client.PostAsync(milano.Ricorrenze(), Internet(milano, fibraMare.Id)));

        Assert.Contains("utenzaId", problema.Errors.Keys);
        Assert.Equal(0, await ConDbAsync(db => db.MovimentiRicorrenti.IgnoreQueryFilters()
            .CountAsync(r => r.AbitazioneId == milano.Client.AbitazioneId)));
    }

    // --- 3.4 Generazione delle bollette ---

    [Fact]
    public async Task Utenza_senza_pagamento_automatico_registra_una_bolletta_da_pagare_e_nessun_movimento()
    {
        var casa = await NuovaCasaAsync();
        var fibra = await FibraAsync(casa);
        var internet = await casa.CreaRicorrenzaAsync(Internet(casa, fibra.Id));

        Oggi(Febbraio3);
        var esecuzione = await casa.EseguiAsync();

        Assert.Equal((0, 1), (esecuzione.MovimentiCreati, esecuzione.BolletteCreate));
        var esito = Assert.Single(esecuzione.Ricorrenze);
        Assert.Equal((0, 1), (esito.Creati, esito.BolletteCreate));
        Assert.Empty(esito.Avvisi);

        var bolletta = Assert.Single(await casa.ElencoAsync());
        Assert.Equal((fibra.Id, 29.90m, Febbraio1), (bolletta.UtenzaId, bolletta.Importo, bolletta.DataScadenza));
        Assert.Equal((Febbraio1, new DateOnly(2027, 2, 28)), (bolletta.PeriodoDal, bolletta.PeriodoAl));
        Assert.Equal((internet.Id, "Internet"), (bolletta.MovimentoRicorrenteId, bolletta.MovimentoRicorrenteNome));
        Assert.Equal(casa.Client.UtenteId, bolletta.CreatoDaUtenteId);
        Assert.Null(bolletta.DataPagamento);
        Assert.Null(bolletta.MovimentoId);
        Assert.Empty(await MovimentiDiAsync(internet.Id));
    }

    [Fact]
    public async Task Utenza_con_pagamento_automatico_registra_la_bolletta_pagata_con_il_movimento()
    {
        var casa = await NuovaCasaAsync();
        var gestore = await casa.Client.CreaFornitoreAsync("FibraNet");
        var fibra = await FibraAsync(casa, pagamentoAutomatico: true, fornitoreId: gestore.Id);
        var internet = await casa.CreaRicorrenzaAsync(Internet(casa, fibra.Id));

        Oggi(Febbraio3);
        var esecuzione = await casa.EseguiAsync();

        Assert.Equal((0, 1), (esecuzione.MovimentiCreati, esecuzione.BolletteCreate));
        var bolletta = Assert.Single(await casa.ElencoAsync());
        Assert.Equal(StatoBolletta.Pagata, bolletta.Stato);
        Assert.Equal(Febbraio1, bolletta.DataPagamento);
        Assert.Equal(casa.Conto, bolletta.ModalitaPagamentoId);

        var movimento = Assert.Single((await casa.MeseAsync(2027, 2)).Movimenti);
        Assert.Equal(bolletta.MovimentoId, movimento.Id);
        Assert.Equal((TipoMovimento.Uscita, 29.90m, Febbraio1), (movimento.Tipo, movimento.Importo, movimento.Data));
        Assert.Equal((casa.Categoria("Utenze"), casa.Conto), (movimento.CategoriaId, movimento.ModalitaPagamentoId));
        Assert.Equal((gestore.Id, "FibraNet"), (movimento.FornitoreId, movimento.FornitoreNome));
        Assert.Equal("Bolletta Fibra casa 01/02/2027–28/02/2027", movimento.Descrizione);
        Assert.Equal(internet.Id, movimento.MovimentoRicorrenteId);
    }

    [Fact]
    public async Task Pagamento_automatico_attivato_dopo_vale_solo_per_le_bollette_successive()
    {
        var casa = await NuovaCasaAsync();
        var fibra = await FibraAsync(casa);
        var internet = await casa.CreaRicorrenzaAsync(Internet(casa, fibra.Id));
        Oggi(Febbraio3);
        await casa.EseguiAsync();

        Oggi(new DateOnly(2027, 2, 10));
        await ModificaUtenzaAsync(casa, fibra, pagamentoAutomatico: true);
        Oggi(new DateOnly(2027, 3, 2));
        await casa.EseguiAsync();

        var bollette = await BolletteDiAsync(internet.Id);
        Assert.Equal(2, bollette.Count);
        Assert.Null(bollette[0].DataPagamento);
        Assert.Equal(new DateOnly(2027, 3, 1), bollette[1].DataPagamento);
        Assert.Equal(new DateOnly(2027, 3, 1), Assert.Single(await MovimentiDiAsync(internet.Id)).Data);
    }

    [Fact]
    public async Task Utenza_disattivata_nel_frattempo_registra_comunque_la_bolletta_con_un_avviso()
    {
        var casa = await NuovaCasaAsync();
        var fibra = await FibraAsync(casa);
        await casa.CreaRicorrenzaAsync(Internet(casa, fibra.Id));
        await ModificaUtenzaAsync(casa, fibra, attiva: false);

        Oggi(Febbraio3);
        var esecuzione = await casa.EseguiAsync();

        Assert.Equal(1, esecuzione.BolletteCreate);
        var avviso = Assert.Single(Assert.Single(esecuzione.Ricorrenze).Avvisi);
        Assert.Contains("Fibra casa", avviso);
        Assert.Contains("Internet", avviso);
    }

    [Fact]
    public async Task Bolletta_generata_due_volte_in_parallelo_resta_una_sola()
    {
        var mario = await NuovaCasaAsync();
        var anna = await CaricaAsync(await ClientAnagrafiche.PerAbitazioneAsync(
            await MembroAsync(mario), mario.Client.AbitazioneId));
        var fibra = await FibraAsync(mario, pagamentoAutomatico: true);
        var internet = await mario.CreaRicorrenzaAsync(Internet(mario, fibra.Id));
        Oggi(new DateOnly(2027, 6, 30));

        var esiti = await Task.WhenAll(
            mario.EseguiAsync(), anna.EseguiAsync(), mario.EseguiAsync(), anna.EseguiAsync());

        var bollette = await BolletteDiAsync(internet.Id);
        var movimenti = await MovimentiDiAsync(internet.Id);
        Assert.Equal(5, bollette.Count);
        Assert.Equal(5, bollette.Select(b => b.DataOccorrenza).Distinct().Count());
        Assert.Equal(5, movimenti.Count);
        Assert.Equal(5, esiti.Sum(e => e.BolletteCreate));
    }

    [Fact]
    public async Task Bolletta_generata_eliminata_non_viene_registrata_di_nuovo()
    {
        var casa = await NuovaCasaAsync();
        var fibra = await FibraAsync(casa);
        await casa.CreaRicorrenzaAsync(Internet(casa, fibra.Id));
        Oggi(Febbraio3);
        await casa.EseguiAsync();
        var bolletta = Assert.Single(await casa.ElencoAsync());

        (await casa.Client.Http.DeleteAsync($"{casa.Bollette()}/{bolletta.Id}")).EnsureSuccessStatusCode();
        var esecuzione = await casa.EseguiAsync();

        Assert.Equal(0, esecuzione.BolletteCreate);
        Assert.Empty(await casa.ElencoAsync());
    }

    [Fact]
    public async Task Generazione_limitata_all_abitazione_della_rotta_anche_per_le_bollette()
    {
        var milano = await NuovaCasaAsync("Mario");
        var nuova = await milano.Client.PostAsync("/api/v1/abitazioni", new AbitazioneRichiesta("Casa al mare"));
        nuova.EnsureSuccessStatusCode();
        var mareId = (await nuova.Content.ReadFromJsonAsync<AbitazioneDto>(ClientAnagrafiche.Json))!.Id;
        var mare = await CaricaAsync(await ClientAnagrafiche.PerAbitazioneAsync(milano.Client.Http, mareId));
        await milano.CreaRicorrenzaAsync(Internet(milano, (await FibraAsync(milano)).Id));
        var internetMare = await mare.CreaRicorrenzaAsync(Internet(mare, (await FibraAsync(mare)).Id));
        Oggi(Febbraio3);

        var esecuzione = await milano.EseguiAsync();

        Assert.Equal(1, esecuzione.BolletteCreate);
        Assert.Single(await milano.ElencoAsync());
        Assert.Empty(await mare.ElencoAsync());
        Assert.Equal(Febbraio1, (await mare.RicorrenzaAsync(internetMare.Id)).ProssimaData);
    }

    // --- 3.5 Eliminazione, collegamento tolto, annullamento, isolamento ---

    [Fact]
    public async Task Eliminazione_di_una_ricorrenza_che_ha_generato_bollette_la_disattiva()
    {
        var casa = await NuovaCasaAsync();
        var fibra = await FibraAsync(casa);
        var internet = await casa.CreaRicorrenzaAsync(Internet(casa, fibra.Id));
        Oggi(Febbraio3);
        await casa.EseguiAsync();

        var risposta = await casa.Client.Http.DeleteAsync($"{casa.Ricorrenze()}/{internet.Id}");

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.False((await casa.RicorrenzaAsync(internet.Id)).Attiva);
        Assert.Single(await casa.ElencoAsync());
    }

    [Fact]
    public async Task Collegamento_tolto_lascia_la_bolletta_e_registra_poi_movimenti_semplici()
    {
        var casa = await NuovaCasaAsync();
        var fibra = await FibraAsync(casa);
        var internet = await casa.CreaRicorrenzaAsync(Internet(casa, fibra.Id));
        Oggi(Febbraio3);
        await casa.EseguiAsync();

        (await casa.Client.PutAsync($"{casa.Ricorrenze()}/{internet.Id}",
            Internet(casa, fibra.Id) with { UtenzaId = null, CategoriaId = casa.Categoria("Casa") }))
            .EnsureSuccessStatusCode();
        Oggi(new DateOnly(2027, 3, 2));
        var esecuzione = await casa.EseguiAsync();

        Assert.Equal((1, 0), (esecuzione.MovimentiCreati, esecuzione.BolletteCreate));
        Assert.Equal(Febbraio1, Assert.Single(await BolletteDiAsync(internet.Id)).DataOccorrenza);
        var marzo = Assert.Single(await MovimentiDiAsync(internet.Id));
        Assert.Equal((new DateOnly(2027, 3, 1), casa.Categoria("Casa")), (marzo.Data, marzo.CategoriaId!.Value));
    }

    [Fact]
    public async Task Utenza_collegata_a_una_ricorrenza_si_disattiva_invece_di_eliminarsi()
    {
        var casa = await NuovaCasaAsync();
        var fibra = await FibraAsync(casa);
        await casa.CreaRicorrenzaAsync(Internet(casa, fibra.Id));

        (await casa.Client.Http.DeleteAsync($"{casa.Utenze()}/{fibra.Id}")).EnsureSuccessStatusCode();

        var utenza = await casa.Client.Http.GetFromJsonAsync<UtenzaDto>($"{casa.Utenze()}/{fibra.Id}", ClientAnagrafiche.Json);
        Assert.False(utenza!.Attiva);
    }

    [Fact]
    public async Task Annullamento_di_un_pagamento_automatico_non_fa_rigenerare_la_bolletta()
    {
        var casa = await NuovaCasaAsync();
        var fibra = await FibraAsync(casa, pagamentoAutomatico: true);
        var internet = await casa.CreaRicorrenzaAsync(Internet(casa, fibra.Id));
        Oggi(Febbraio3);
        await casa.EseguiAsync();
        var bolletta = Assert.Single(await casa.ElencoAsync());

        (await casa.Client.Http.DeleteAsync($"{casa.Bollette()}/{bolletta.Id}/pagamento")).EnsureSuccessStatusCode();
        var esecuzione = await casa.EseguiAsync();

        Assert.Equal(0, esecuzione.BolletteCreate);
        var annullata = await casa.BollettaAsync(bolletta.Id);
        Assert.Null(annullata.DataPagamento);
        Assert.Null(annullata.MovimentoId);
        Assert.Single(await BolletteDiAsync(internet.Id));
        Assert.Empty(await MovimentiDiAsync(internet.Id));
    }

    [Fact]
    public async Task Bolletta_generata_di_un_altra_abitazione_risponde_404()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        await mare.CreaRicorrenzaAsync(Internet(mare, (await FibraAsync(mare)).Id));
        Oggi(Febbraio3);
        await mare.EseguiAsync();
        var generata = Assert.Single(await mare.ElencoAsync());

        var risposta = await milano.Client.Http.GetAsync($"{milano.Bollette()}/{generata.Id}");

        Assert.Equal(HttpStatusCode.NotFound, risposta.StatusCode);
    }
}
