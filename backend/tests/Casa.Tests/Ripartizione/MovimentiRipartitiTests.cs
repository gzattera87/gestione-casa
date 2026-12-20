using System.Net;
using System.Net.Http.Json;
using Casa.Api.Anagrafiche;
using Casa.Api.Bollette;
using Casa.Api.Movimenti;
using Casa.Api.Ricorrenze;
using Casa.Api.Ripartizione;
using Casa.Api.Utenze;
using Casa.Domain;
using Casa.Infrastructure.Ripartizione;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Bollette;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;

namespace Casa.Tests.Ripartizione;

// 3.2 / 3.3 — Pagatore, divisione e quote delle uscite
public sealed class MovimentiRipartitiTests(DatabaseFixture database) : RipartizioneTestBase(database)
{
    /// <summary>Mario (Amministratore) e Anna nella casa di Mario, ripartizione attiva dal 01/01/2027.</summary>
    private sealed record Scenario(
        CasaDiProva Mario,
        CasaDiProva Anna,
        int CartaAnna,
        int ContoComune)
    {
        public int MarioId => Mario.Client.UtenteId;
        public int AnnaId => Anna.Client.UtenteId;
        public int Casa => Mario.Client.AbitazioneId;
    }

    private async Task<Scenario> ScenarioAsync(bool attiva = true, DateOnly? dal = null)
    {
        var (mario, anna) = await MarioEAnnaAsync();
        var casa = mario.AbitazioneId;
        if (attiva)
        {
            var risposta = await ImpostaAsync(mario, casa, true, dal ?? Gennaio1);
            Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        }

        var cartaAnna = await mario.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Carta Anna", TipoModalita.Carta, anna.UtenteId));
        var contoComune = await mario.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Conto comune", TipoModalita.Conto));
        var annaInCasa = await ClientAnagrafiche.PerAbitazioneAsync(anna.Http, casa);
        return new Scenario(await CaricaAsync(mario), await CaricaAsync(annaInCasa), cartaAnna.Id, contoComune.Id);
    }

    private static MovimentoRichiesta Uscita(
        CasaDiProva casa,
        decimal importo,
        int modalita,
        DateOnly? data = null,
        PagatoDaRichiesta? pagatoDa = null,
        DivisioneSpesa? divisione = null,
        List<QuotaRichiesta>? quote = null,
        string? descrizione = null) =>
        new(TipoMovimento.Uscita, data ?? Gennaio10, importo, casa.Categoria("Spesa alimentare"), modalita,
            Descrizione: descrizione, PagatoDa: pagatoDa, Divisione: divisione, Quote: quote);

    private static async Task<MovimentoDto> ModificaAsync(CasaDiProva casa, int id, MovimentoRichiesta richiesta)
    {
        var risposta = await casa.Client.PutAsync($"{casa.Movimenti}/{id}", richiesta);
        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        return (await risposta.Content.ReadFromJsonAsync<MovimentoDto>(ClientAnagrafiche.Json))!;
    }

    private static async Task<MovimentoDto> DettaglioAsync(CasaDiProva casa, int id) =>
        (await casa.Client.Http.GetFromJsonAsync<MovimentoDto>($"{casa.Movimenti}/{id}", ClientAnagrafiche.Json))!;

    private static IEnumerable<(int, decimal)> Quote(MovimentoDto movimento) =>
        movimento.Quote.Select(q => (q.UtenteId, q.Importo));

    [Fact]
    public async Task Carta_personale()
    {
        var s = await ScenarioAsync();

        var movimento = await s.Anna.CreaAsync(Uscita(s.Anna, 60m, s.CartaAnna));

        Assert.Equal(s.AnnaId, movimento.PagatoDaUtenteId);
        Assert.Equal("Anna", movimento.PagatoDaNome);
        Assert.Equal(DivisioneSpesa.Quote, movimento.Divisione);
        Assert.Equal([(s.MarioId, 30m), (s.AnnaId, 30m)], Quote(movimento));
        Assert.Equal(["Mario", "Anna"], movimento.Quote.Select(q => q.Nome));
    }

    [Fact]
    public async Task Modalita_senza_titolare_su_conto_personale_propone_l_intestatario()
    {
        var s = await ScenarioAsync();
        var contoAnna = await s.Mario.Client.CreaContoAsync("Conto Anna", s.AnnaId);
        var bonifico = await s.Mario.Client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Bonifico", TipoModalita.Conto, ContoId: contoAnna.Id));

        var movimento = await s.Mario.CreaAsync(Uscita(s.Mario, 60m, bonifico.Id));

        Assert.Equal(s.AnnaId, movimento.PagatoDaUtenteId);
    }

    [Fact]
    public async Task Modalita_senza_titolare_su_conto_cointestato_non_ha_pagatore()
    {
        var s = await ScenarioAsync();
        var famiglia = await s.Mario.Client.CreaContoAsync("Conto famiglia", s.MarioId, s.AnnaId);
        var bonifico = await s.Mario.Client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Bonifico famiglia", TipoModalita.Conto, ContoId: famiglia.Id));

        var movimento = await s.Mario.CreaAsync(Uscita(s.Mario, 60m, bonifico.Id));

        Assert.Null(movimento.PagatoDaUtenteId);
        Assert.Empty(movimento.Quote);
    }

    [Fact]
    public async Task Titolare_della_modalita_prevale_sul_conto()
    {
        var s = await ScenarioAsync();
        var famiglia = await s.Mario.Client.CreaContoAsync("Conto famiglia", s.MarioId, s.AnnaId);
        var bancomat = await s.Mario.Client.CreaModalitaAsync(
            new ModalitaPagamentoRichiesta("Bancomat Anna", TipoModalita.Carta, s.AnnaId, ContoId: famiglia.Id));

        var movimento = await s.Anna.CreaAsync(Uscita(s.Anna, 60m, bancomat.Id));

        Assert.Equal(s.AnnaId, movimento.PagatoDaUtenteId);
    }

    [Fact]
    public async Task Intestatario_unico_ex_membro_non_e_proposto()
    {
        var s = await ScenarioAsync();
        var contoAnna = await s.Mario.Client.CreaContoAsync("Conto Anna", s.AnnaId);
        var bonifico = await s.Mario.Client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Bonifico", TipoModalita.Conto, ContoId: contoAnna.Id));
        Assert.Equal(HttpStatusCode.NoContent, (await s.Anna.Client.Http.DeleteAsync(Url(s.Casa, "membri/me"))).StatusCode);

        var movimento = await s.Mario.CreaAsync(Uscita(s.Mario, 60m, bonifico.Id));

        Assert.Null(movimento.PagatoDaUtenteId);
    }

    [Fact]
    public async Task Conto_cointestato()
    {
        var s = await ScenarioAsync();

        var movimento = await s.Mario.CreaAsync(Uscita(s.Mario, 60m, s.ContoComune));

        Assert.Null(movimento.PagatoDaUtenteId);
        Assert.Null(movimento.Divisione);
        Assert.Empty(movimento.Quote);
    }

    [Fact]
    public async Task Pagatore_indicato_a_mano()
    {
        var s = await ScenarioAsync();

        var movimento = await s.Mario.CreaAsync(Uscita(s.Mario, 60m, s.CartaAnna, pagatoDa: new PagatoDaRichiesta(s.MarioId)));

        Assert.Equal(s.MarioId, movimento.PagatoDaUtenteId);
        Assert.Equal(DivisioneSpesa.Quote, movimento.Divisione);
    }

    [Fact]
    public async Task Soldi_comuni_indicati_a_mano()
    {
        var s = await ScenarioAsync();

        var movimento = await s.Mario.CreaAsync(Uscita(s.Mario, 60m, s.CartaAnna, pagatoDa: new PagatoDaRichiesta(null)));

        Assert.Null(movimento.PagatoDaUtenteId);
        Assert.Null(movimento.Divisione);
        Assert.Empty(movimento.Quote);
    }

    [Fact]
    public async Task Pagatore_non_membro()
    {
        var s = await ScenarioAsync();
        var estraneo = await NuovoUtenteAsync("Luca");

        var risposta = await s.Mario.PostAsync(Uscita(s.Mario, 60m, s.CartaAnna, pagatoDa: new PagatoDaRichiesta(estraneo.UtenteId)));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        Assert.Empty((await s.Mario.MeseAsync(2027, 1)).Movimenti);
    }

    [Fact]
    public async Task Uscita_precedente_alla_data_di_inizio()
    {
        var s = await ScenarioAsync();

        var movimento = await s.Anna.CreaAsync(Uscita(s.Anna, 60m, s.CartaAnna, data: new DateOnly(2026, 12, 20)));

        Assert.Null(movimento.Divisione);
        Assert.Empty(movimento.Quote);
    }

    [Fact]
    public async Task Ripartizione_disattivata()
    {
        var s = await ScenarioAsync(attiva: false);

        var movimento = await s.Anna.CreaAsync(Uscita(s.Anna, 60m, s.CartaAnna));

        Assert.Null(movimento.PagatoDaUtenteId);
        Assert.Null(movimento.Divisione);
        Assert.Empty(movimento.Quote);
    }

    [Fact]
    public async Task Entrate_e_giroconti_non_si_ripartiscono()
    {
        var s = await ScenarioAsync();

        var entrata = await s.Anna.EntrataAsync(100m, Gennaio10, modalita: s.CartaAnna);
        var giroconto = await s.Anna.GirocontoAsync(100m, Gennaio10, s.ContoComune, s.CartaAnna);

        Assert.All([entrata, giroconto], m =>
        {
            Assert.Null(m.PagatoDaUtenteId);
            Assert.Null(m.Divisione);
            Assert.Empty(m.Quote);
        });
    }

    [Fact]
    public async Task Spesa_personale()
    {
        var s = await ScenarioAsync();

        var movimento = await s.Anna.CreaAsync(Uscita(s.Anna, 30m, s.CartaAnna, divisione: DivisioneSpesa.Personale));

        Assert.Equal(DivisioneSpesa.Personale, movimento.Divisione);
        Assert.Equal([(s.AnnaId, 30m)], Quote(movimento));
    }

    [Fact]
    public async Task Divisione_personalizzata()
    {
        var s = await ScenarioAsync();

        var movimento = await s.Mario.CreaAsync(Uscita(s.Mario, 80m, s.CartaAnna,
            pagatoDa: new PagatoDaRichiesta(s.MarioId),
            divisione: DivisioneSpesa.Personalizzata,
            quote: [new QuotaRichiesta(s.MarioId, 50m), new QuotaRichiesta(s.AnnaId, 30m)]));

        Assert.Equal(DivisioneSpesa.Personalizzata, movimento.Divisione);
        Assert.Equal([(s.MarioId, 50m), (s.AnnaId, 30m)], Quote(movimento));
    }

    [Fact]
    public async Task Somma_personalizzata_errata()
    {
        var s = await ScenarioAsync();

        var risposta = await s.Mario.PostAsync(Uscita(s.Mario, 80m, s.CartaAnna,
            divisione: DivisioneSpesa.Personalizzata,
            quote: [new QuotaRichiesta(s.MarioId, 50m), new QuotaRichiesta(s.AnnaId, 25m)]));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        Assert.Empty((await s.Mario.MeseAsync(2027, 1)).Movimenti);
    }

    [Fact]
    public async Task Quote_senza_divisione_personalizzata_sono_rifiutate()
    {
        var s = await ScenarioAsync();

        var risposta = await s.Mario.PostAsync(Uscita(s.Mario, 80m, s.CartaAnna,
            divisione: DivisioneSpesa.Quote, quote: [new QuotaRichiesta(s.MarioId, 80m)]));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Pesi_cambiati_dopo()
    {
        var s = await ScenarioAsync();
        var gennaio = await s.Anna.CreaAsync(Uscita(s.Anna, 100m, s.CartaAnna));

        await AttivaAsync(s.Mario.Client, s.Casa, new PesoRichiesta(s.MarioId, 3), new PesoRichiesta(s.AnnaId, 2));
        // Modificare solo la descrizione non ricalcola le quote.
        var modificato = await ModificaAsync(s.Anna, gennaio.Id, Uscita(s.Anna, 100m, s.CartaAnna, descrizione: "Spesa grande"));

        Assert.Equal([(s.MarioId, 50m), (s.AnnaId, 50m)], Quote(modificato));
        Assert.Equal([(s.MarioId, 50m), (s.AnnaId, 50m)], Quote(await DettaglioAsync(s.Mario, gennaio.Id)));

        var febbraio = await s.Anna.CreaAsync(Uscita(s.Anna, 100m, s.CartaAnna, data: new DateOnly(2027, 2, 5)));
        Assert.Equal([(s.MarioId, 60m), (s.AnnaId, 40m)], Quote(febbraio));
    }

    [Fact]
    public async Task Modifica_dell_importo()
    {
        var s = await ScenarioAsync();
        var movimento = await s.Anna.CreaAsync(Uscita(s.Anna, 100m, s.CartaAnna));
        await AttivaAsync(s.Mario.Client, s.Casa, new PesoRichiesta(s.MarioId, 3), new PesoRichiesta(s.AnnaId, 2));

        var modificato = await ModificaAsync(s.Anna, movimento.Id, Uscita(s.Anna, 120m, s.CartaAnna));

        Assert.Equal([(s.MarioId, 72m), (s.AnnaId, 48m)], Quote(modificato));
    }

    [Fact]
    public async Task Modifica_conserva_la_divisione_salvata_se_non_indicata()
    {
        var s = await ScenarioAsync();
        var movimento = await s.Anna.CreaAsync(Uscita(s.Anna, 30m, s.CartaAnna, divisione: DivisioneSpesa.Personale));

        var modificato = await ModificaAsync(s.Anna, movimento.Id, Uscita(s.Anna, 40m, s.CartaAnna));

        Assert.Equal(DivisioneSpesa.Personale, modificato.Divisione);
        Assert.Equal([(s.AnnaId, 40m)], Quote(modificato));
    }

    [Fact]
    public async Task Diventare_un_entrata_toglie_le_quote()
    {
        var s = await ScenarioAsync();
        var movimento = await s.Anna.CreaAsync(Uscita(s.Anna, 100m, s.CartaAnna));

        var entrata = await ModificaAsync(s.Anna, movimento.Id, new MovimentoRichiesta(
            TipoMovimento.Entrata, Gennaio10, 100m, s.Anna.Categoria("Stipendio"), s.CartaAnna));

        Assert.Null(entrata.PagatoDaUtenteId);
        Assert.Null(entrata.Divisione);
        Assert.Empty(entrata.Quote);
    }

    [Fact]
    public async Task Pagatore_ex_membro_resta_valido_in_modifica()
    {
        var s = await ScenarioAsync();
        var movimento = await s.Anna.CreaAsync(Uscita(s.Anna, 100m, s.CartaAnna));
        var rimozione = await s.Mario.Client.Http.DeleteAsync(
            Url(s.Casa, $"membri/{await MembroIdAsync(s.Mario.Client, s.Casa, s.Anna.Client)}"));
        Assert.Equal(HttpStatusCode.NoContent, rimozione.StatusCode);

        var modificato = await ModificaAsync(s.Mario, movimento.Id,
            Uscita(s.Mario, 100m, s.CartaAnna, pagatoDa: new PagatoDaRichiesta(s.AnnaId), descrizione: "Nota"));

        Assert.Equal(s.AnnaId, modificato.PagatoDaUtenteId);
        Assert.Equal([(s.MarioId, 50m), (s.AnnaId, 50m)], Quote(modificato));
    }

    [Fact]
    public async Task Bolletta_pagata()
    {
        var s = await ScenarioAsync();
        var gas = await s.Anna.CreaUtenzaAsync(new UtenzaRichiesta("Gas casa", TipoUtenza.Gas, CodiceFornitura: "PDR123"));
        var bolletta = await s.Anna.CreaBollettaAsync(new BollettaRichiesta(
            gas.Id, new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 31), 90.01m, new DateOnly(2027, 1, 20)));

        var pagamento = await s.Anna.PagaAsync(bolletta.Id, new DateOnly(2027, 1, 18), s.CartaAnna);
        Assert.Equal(HttpStatusCode.OK, pagamento.StatusCode);
        var pagata = (await pagamento.Content.ReadFromJsonAsync<BollettaDto>(ClientAnagrafiche.Json))!;
        var movimento = await DettaglioAsync(s.Mario, pagata.MovimentoId!.Value);

        Assert.Equal(s.AnnaId, movimento.PagatoDaUtenteId);
        Assert.Equal(DivisioneSpesa.Quote, movimento.Divisione);
        Assert.Equal([(s.MarioId, 45.01m), (s.AnnaId, 45m)], Quote(movimento));

        // L'importo della bolletta cambia: le quote seguono.
        var modifica = await s.Anna.Client.PutAsync($"{s.Anna.Bollette()}/{bolletta.Id}", new BollettaRichiesta(
            gas.Id, new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 31), 100m, new DateOnly(2027, 1, 20)));
        Assert.Equal(HttpStatusCode.OK, modifica.StatusCode);
        Assert.Equal([(s.MarioId, 50m), (s.AnnaId, 50m)], Quote(await DettaglioAsync(s.Mario, movimento.Id)));
    }

    [Fact]
    public async Task Bolletta_con_quota_di_conguaglio_ripartisce_l_importo_del_movimento()
    {
        var s = await ScenarioAsync();
        var gas = await s.Anna.CreaUtenzaAsync(new UtenzaRichiesta("Gas casa", TipoUtenza.Gas, CodiceFornitura: "PDR123"));
        var bolletta = await s.Anna.CreaBollettaAsync(new BollettaRichiesta(
            gas.Id, new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 31), 300m, new DateOnly(2027, 1, 20),
            Conguaglio: true, QuotaConguaglio: 120m));

        var pagamento = await s.Anna.PagaAsync(bolletta.Id, new DateOnly(2027, 1, 18), s.CartaAnna);
        Assert.Equal(HttpStatusCode.OK, pagamento.StatusCode);
        var pagata = (await pagamento.Content.ReadFromJsonAsync<BollettaDto>(ClientAnagrafiche.Json))!;

        Assert.Equal(
            [(s.MarioId, 90m), (s.AnnaId, 90m)], Quote(await DettaglioAsync(s.Mario, pagata.MovimentoId!.Value)));
    }

    [Fact]
    public async Task Movimenti_ricorrenti_si_ripartiscono()
    {
        var s = await ScenarioAsync(dal: new DateOnly(2026, 1, 1));
        var crea = await s.Anna.Client.PostAsync($"/api/v1/abitazioni/{s.Casa}/ricorrenze", new RicorrenzaRichiesta(
            "Abbonamento", TipoMovimento.Uscita, 20m, s.Anna.Categoria("Spesa alimentare"), s.CartaAnna,
            FrequenzaRicorrenza.Mensile, 1, new DateOnly(2026, 11, 1)));
        Assert.Equal(HttpStatusCode.Created, crea.StatusCode);
        await s.Anna.Client.Http.PostAsync($"/api/v1/abitazioni/{s.Casa}/ricorrenze/esegui", null);

        var generato = Assert.Single((await s.Mario.MeseAsync(2026, 11)).Movimenti);

        Assert.Equal(s.AnnaId, generato.PagatoDaUtenteId);
        Assert.Equal([(s.MarioId, 10m), (s.AnnaId, 10m)], Quote(generato));
    }
}
