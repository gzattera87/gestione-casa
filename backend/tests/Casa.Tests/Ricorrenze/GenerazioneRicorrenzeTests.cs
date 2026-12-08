using System.Net;
using System.Net.Http.Json;
using Casa.Api.Abitazioni;
using Casa.Api.Anagrafiche;
using Casa.Api.Movimenti;
using Casa.Api.Ricorrenze;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.Ricorrenze;

// 4.1–4.4 — Generazione dei movimenti dovuti: date, idempotenza, concorrenza, avvisi, movimenti generati.
public sealed class GenerazioneRicorrenzeTests(DatabaseFixture database) : RicorrenzeTestBase(database)
{
    private static readonly DateOnly Gennaio5 = new(2027, 1, 5);

    private Task<List<Movimento>> MovimentiDiAsync(int ricorrenzaId) =>
        ConDbAsync(db => db.Movimenti.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.MovimentoRicorrenteId == ricorrenzaId)
            .OrderBy(m => m.DataOccorrenza)
            .ToListAsync());

    [Fact]
    public async Task Prima_apertura_dopo_la_scadenza_registra_l_occorrenza_dovuta()
    {
        var casa = await NuovaCasaAsync();
        var affitto = await casa.CreaRicorrenzaAsync(casa.Affitto(Gennaio5));
        Oggi(new DateOnly(2027, 1, 6));
        await casa.EseguiAsync();

        Oggi(new DateOnly(2027, 2, 7));
        var esecuzione = await casa.EseguiAsync();

        Assert.Equal(1, esecuzione.MovimentiCreati);
        var esito = Assert.Single(esecuzione.Ricorrenze);
        Assert.Equal(("Affitto", 1), (esito.Nome, esito.Creati));
        Assert.Empty(esito.Avvisi);
        var febbraio = Assert.Single((await casa.MeseAsync(2027, 2)).Movimenti);
        Assert.Equal(new DateOnly(2027, 2, 5), febbraio.Data);
        Assert.Equal(TipoMovimento.Uscita, febbraio.Tipo);
        Assert.Equal(750m, febbraio.Importo);
        Assert.Equal(casa.Categoria("Casa"), febbraio.CategoriaId);
        Assert.Equal(casa.Client.UtenteId, febbraio.CreatoDaUtenteId);
        Assert.Equal(affitto.Id, febbraio.MovimentoRicorrenteId);
        Assert.Equal("Affitto", febbraio.RicorrenzaNome);
    }

    [Fact]
    public async Task Piu_occorrenze_arretrate_sono_registrate_tutte_alla_prima_apertura()
    {
        var casa = await NuovaCasaAsync();
        var affitto = await casa.CreaRicorrenzaAsync(casa.Affitto(new DateOnly(2027, 2, 5)));

        Oggi(new DateOnly(2027, 4, 20));
        var esecuzione = await casa.EseguiAsync();

        Assert.Equal(3, esecuzione.MovimentiCreati);
        Assert.Equal(
            [new DateOnly(2027, 2, 5), new DateOnly(2027, 3, 5), new DateOnly(2027, 4, 5)],
            (await MovimentiDiAsync(affitto.Id)).Select(m => m.Data));
        Assert.Equal(new DateOnly(2027, 5, 5), (await casa.RicorrenzaAsync(affitto.Id)).ProssimaData);
    }

    [Fact]
    public async Task Occorrenza_futura_non_e_ancora_registrata()
    {
        var casa = await NuovaCasaAsync();
        var affitto = await casa.CreaRicorrenzaAsync(casa.Affitto(Gennaio5));

        Oggi(new DateOnly(2027, 3, 4));
        await casa.EseguiAsync();

        Assert.Equal(
            [Gennaio5, new DateOnly(2027, 2, 5)],
            (await MovimentiDiAsync(affitto.Id)).Select(m => m.Data));
        Assert.Empty((await casa.MeseAsync(2027, 3)).Movimenti);
    }

    [Fact]
    public async Task Fine_raggiunta_per_data_conclude_la_ricorrenza()
    {
        var casa = await NuovaCasaAsync();
        var affitto = await casa.CreaRicorrenzaAsync(casa.Affitto(Gennaio5) with { DataFine = new DateOnly(2027, 3, 31) });

        Oggi(new DateOnly(2027, 12, 1));
        var esecuzione = await casa.EseguiAsync();

        Assert.Equal(3, esecuzione.MovimentiCreati);
        Assert.True((await casa.RicorrenzaAsync(affitto.Id)).Conclusa);
    }

    [Fact]
    public async Task Ricorrenza_sospesa_non_genera()
    {
        var casa = await NuovaCasaAsync();
        var affitto = await casa.CreaRicorrenzaAsync(casa.Affitto(Gennaio5));
        (await casa.AzioneAsync(affitto.Id, "sospendi")).EnsureSuccessStatusCode();

        Oggi(new DateOnly(2027, 3, 1));
        var esecuzione = await casa.EseguiAsync();

        Assert.Equal(0, esecuzione.MovimentiCreati);
        Assert.Empty(await MovimentiDiAsync(affitto.Id));
    }

    [Fact]
    public async Task Modalita_disattivata_registra_comunque_e_restituisce_un_avviso()
    {
        var casa = await NuovaCasaAsync();
        var bancomat = await casa.Client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Bancomat", TipoModalita.Carta));
        var affitto = await casa.CreaRicorrenzaAsync(casa.Affitto(Gennaio5) with { ModalitaPagamentoId = bancomat.Id });
        (await casa.Client.Http.DeleteAsync($"{casa.Client.Modalita}/{bancomat.Id}")).EnsureSuccessStatusCode();

        Oggi(new DateOnly(2027, 1, 10));
        var esecuzione = await casa.EseguiAsync();

        Assert.Equal(1, esecuzione.MovimentiCreati);
        var avviso = Assert.Single(Assert.Single(esecuzione.Ricorrenze).Avvisi);
        Assert.Contains("Affitto", avviso);
        Assert.Equal(bancomat.Id, Assert.Single(await MovimentiDiAsync(affitto.Id)).ModalitaPagamentoId);
    }

    [Fact]
    public async Task Due_esecuzioni_in_parallelo_registrano_un_solo_movimento_per_occorrenza()
    {
        var mario = await NuovaCasaAsync();
        var anna = await CaricaAsync(await ClientAnagrafiche.PerAbitazioneAsync(
            await MembroAsync(mario), mario.Client.AbitazioneId));
        var affitto = await mario.CreaRicorrenzaAsync(mario.Affitto(Gennaio5));
        var palestra = await mario.CreaRicorrenzaAsync(mario.Affitto(Gennaio5, 40m) with { Nome = "Palestra", Frequenza = FrequenzaRicorrenza.Settimanale });
        Oggi(new DateOnly(2027, 6, 30));

        var esiti = await Task.WhenAll(
            mario.EseguiAsync(), anna.EseguiAsync(), mario.EseguiAsync(), anna.EseguiAsync());

        var movimentiAffitto = await MovimentiDiAsync(affitto.Id);
        var movimentiPalestra = await MovimentiDiAsync(palestra.Id);
        Assert.Equal(6, movimentiAffitto.Count);
        Assert.Equal(26, movimentiPalestra.Count);
        Assert.Equal(32, esiti.Sum(e => e.MovimentiCreati));
        Assert.Equal(movimentiPalestra.Count, movimentiPalestra.Select(m => m.DataOccorrenza).Distinct().Count());
    }

    [Fact]
    public async Task Movimento_generato_eliminato_non_viene_registrato_di_nuovo()
    {
        var casa = await NuovaCasaAsync();
        await casa.CreaRicorrenzaAsync(casa.Affitto(new DateOnly(2027, 2, 5)));
        Oggi(new DateOnly(2027, 2, 7));
        await casa.EseguiAsync();
        var febbraio = Assert.Single((await casa.MeseAsync(2027, 2)).Movimenti);

        (await casa.Client.Http.DeleteAsync($"{casa.Movimenti}/{febbraio.Id}")).EnsureSuccessStatusCode();
        var esecuzione = await casa.EseguiAsync();

        Assert.Equal(0, esecuzione.MovimentiCreati);
        Assert.Empty((await casa.MeseAsync(2027, 2)).Movimenti);
    }

    [Fact]
    public async Task Modifica_di_un_movimento_generato_non_cambia_la_ricorrenza()
    {
        var casa = await NuovaCasaAsync();
        var affitto = await casa.CreaRicorrenzaAsync(casa.Affitto(new DateOnly(2027, 2, 5)));
        Oggi(new DateOnly(2027, 2, 7));
        await casa.EseguiAsync();
        var febbraio = Assert.Single((await casa.MeseAsync(2027, 2)).Movimenti);

        var risposta = await casa.Client.PutAsync($"{casa.Movimenti}/{febbraio.Id}", new MovimentoRichiesta(
            TipoMovimento.Uscita, new DateOnly(2027, 2, 6), 760m, casa.Categoria("Casa"), casa.Conto));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var modificato = (await risposta.Content.ReadFromJsonAsync<MovimentoDto>(ClientAnagrafiche.Json))!;
        Assert.Equal(760m, modificato.Importo);
        Assert.Equal(affitto.Id, modificato.MovimentoRicorrenteId);
        Assert.Equal(750m, (await casa.RicorrenzaAsync(affitto.Id)).Importo);
        // La data cambiata non fa rigenerare l'occorrenza del 05/02.
        Assert.Equal(0, (await casa.EseguiAsync()).MovimentiCreati);
    }

    /// <summary>Un secondo membro ("Anna") entra nell'abitazione di <paramref name="casa"/> con un invito.</summary>
    private async Task<HttpClient> MembroAsync(Movimenti.CasaDiProva casa)
    {
        var anna = Factory.ClientPer(TokenDiProva.NuovoUid(), nome: "Anna");
        await ClientAnagrafiche.CreaAsync(anna);
        var invito = await casa.Client.PostAsync(
            $"/api/v1/abitazioni/{casa.Client.AbitazioneId}/inviti", new InvitoRichiesta(RuoloAbitazione.Membro));
        invito.EnsureSuccessStatusCode();
        var link = (await invito.Content.ReadFromJsonAsync<InvitoDto>(ClientAnagrafiche.Json))!.Link;
        (await anna.PostAsync($"/api/v1/inviti/{link[(link.LastIndexOf('/') + 1)..]}/accetta", null)).EnsureSuccessStatusCode();
        return anna;
    }
}
