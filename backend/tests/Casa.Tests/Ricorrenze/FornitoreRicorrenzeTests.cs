using System.Net;
using System.Net.Http.Json;
using Casa.Api.Ricorrenze;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;
using Microsoft.AspNetCore.Mvc;

namespace Casa.Tests.Ricorrenze;

// movimenti-ricorrenti — Fornitore della ricorrenza, copiato nei movimenti generati.
public sealed class FornitoreRicorrenzeTests(DatabaseFixture database) : RicorrenzeTestBase(database)
{
    private static readonly DateOnly Gennaio1 = new(2027, 1, 1);

    private static RicorrenzaRichiesta Palestra(CasaDiProva casa, int? fornitore) =>
        new("Palestra", TipoMovimento.Uscita, 40m, casa.Categoria("Svago"), casa.Conto,
            FrequenzaRicorrenza.Mensile, 1, Gennaio1, FornitoreId: fornitore);

    [Fact]
    public async Task Palestra_con_fornitore_lo_riporta_in_ogni_movimento_generato()
    {
        var casa = await NuovaCasaAsync();
        var fitClub = await casa.Client.CreaFornitoreAsync("FitClub");

        var palestra = await casa.CreaRicorrenzaAsync(Palestra(casa, fitClub.Id));
        Oggi(new DateOnly(2027, 2, 15));
        await casa.EseguiAsync();

        Assert.Equal((fitClub.Id, "FitClub"), (palestra.FornitoreId, palestra.FornitoreNome));
        var generati = (await casa.MeseAsync(2027, 1)).Movimenti.Concat((await casa.MeseAsync(2027, 2)).Movimenti).ToList();
        Assert.Equal(2, generati.Count);
        Assert.All(generati, m => Assert.Equal((fitClub.Id, "FitClub"), (m.FornitoreId, m.FornitoreNome)));
    }

    [Fact]
    public async Task Giroconto_ricorrente_con_fornitore_risponde_400_sul_campo_fornitoreId()
    {
        var casa = await NuovaCasaAsync();
        var fitClub = await casa.Client.CreaFornitoreAsync("FitClub");

        var risposta = await casa.Client.PostAsync(casa.Ricorrenze(), new RicorrenzaRichiesta(
            "Risparmio", TipoMovimento.Giroconto, 100m, null, casa.Conto, FrequenzaRicorrenza.Mensile, 1, Gennaio1,
            ModalitaDestinazioneId: casa.Contanti, FornitoreId: fitClub.Id));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        var problema = await risposta.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("fornitoreId", problema!.Errors.Keys);
    }

    [Fact]
    public async Task Fornitore_di_un_altra_abitazione_risponde_400_e_non_salva_nulla()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        var bagni = await mare.Client.CreaFornitoreAsync("Bagni Aurora");

        var risposta = await milano.Client.PostAsync(milano.Ricorrenze(), Palestra(milano, bagni.Id));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        var elenco = await milano.Client.Http.GetFromJsonAsync<List<RicorrenzaDto>>($"{milano.Ricorrenze()}?includiInattive=true", ClientAnagrafiche.Json);
        Assert.Empty(elenco!);
    }

    [Fact]
    public async Task Nuova_ricorrenza_con_fornitore_disattivato_risponde_400()
    {
        var casa = await NuovaCasaAsync();
        var fitClub = await casa.Client.CreaFornitoreAsync("FitClub");
        await casa.CreaAsync(new Api.Movimenti.MovimentoRichiesta(
            TipoMovimento.Uscita, Gennaio1, 10m, casa.Categoria("Svago"), casa.Conto, FornitoreId: fitClub.Id));
        await casa.Client.EliminaFornitoreAsync(fitClub.Id);

        var risposta = await casa.Client.PostAsync(casa.Ricorrenze(), Palestra(casa, fitClub.Id));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Fornitore_disattivato_registra_comunque_il_movimento_con_un_avviso()
    {
        var casa = await NuovaCasaAsync();
        var fitClub = await casa.Client.CreaFornitoreAsync("FitClub");
        var palestra = await casa.CreaRicorrenzaAsync(Palestra(casa, fitClub.Id) with { DataInizio = new DateOnly(2027, 2, 1) });
        // Usato dalla ricorrenza: l'eliminazione lo disattiva.
        await casa.Client.EliminaFornitoreAsync(fitClub.Id);

        Oggi(new DateOnly(2027, 2, 3));
        var esecuzione = await casa.EseguiAsync();

        Assert.Equal(1, esecuzione.MovimentiCreati);
        var avviso = Assert.Single(Assert.Single(esecuzione.Ricorrenze).Avvisi);
        Assert.Contains("fornitore", avviso);
        Assert.Contains("Palestra", avviso);
        var movimento = Assert.Single((await casa.MeseAsync(2027, 2)).Movimenti);
        Assert.Equal((palestra.Id, fitClub.Id), (movimento.MovimentoRicorrenteId, movimento.FornitoreId));
    }

    [Fact]
    public async Task Modifica_con_fornitore_disattivato_gia_indicato_e_accettata()
    {
        var casa = await NuovaCasaAsync();
        var fitClub = await casa.Client.CreaFornitoreAsync("FitClub");
        var palestra = await casa.CreaRicorrenzaAsync(Palestra(casa, fitClub.Id));
        await casa.Client.EliminaFornitoreAsync(fitClub.Id);

        var risposta = await casa.Client.PutAsync($"{casa.Ricorrenze()}/{palestra.Id}", Palestra(casa, fitClub.Id) with { Importo = 45m });

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
    }
}
