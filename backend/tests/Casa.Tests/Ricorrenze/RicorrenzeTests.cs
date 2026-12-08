using System.Net;
using System.Net.Http.Json;
using Casa.Api.Anagrafiche;
using Casa.Api.Movimenti;
using Casa.Api.Ricorrenze;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.Ricorrenze;

// 3.1–3.3 — Definizione, validazione, modifica, salto, sospensione ed eliminazione delle ricorrenze.
public sealed class RicorrenzeTests(DatabaseFixture database) : RicorrenzeTestBase(database)
{
    private static readonly DateOnly Gennaio5 = new(2027, 1, 5);

    [Fact]
    public async Task Affitto_mensile_e_salvato_attivo_con_le_prossime_date()
    {
        var casa = await NuovaCasaAsync();

        var risposta = await casa.Client.PostAsync(casa.Ricorrenze(), casa.Affitto(Gennaio5));

        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        var affitto = (await risposta.Content.ReadFromJsonAsync<RicorrenzaDto>(ClientAnagrafiche.Json))!;
        Assert.True(affitto.Id > 0);
        Assert.True(affitto.Attiva);
        Assert.False(affitto.Conclusa);
        Assert.Equal("Casa", affitto.CategoriaNome);
        Assert.Equal("Conto corrente", affitto.ModalitaNome);
        Assert.Equal([Gennaio5, new DateOnly(2027, 2, 5), new DateOnly(2027, 3, 5)], affitto.ProssimeDate);
        Assert.Equal(Gennaio5, affitto.ProssimaData);
        Assert.Equal(0, affitto.Arretrati);
    }

    [Fact]
    public async Task Rate_generano_al_massimo_il_numero_di_occorrenze_e_poi_la_ricorrenza_e_conclusa()
    {
        var casa = await NuovaCasaAsync();
        var rata = await casa.CreaRicorrenzaAsync(casa.Affitto(new DateOnly(2027, 2, 15), 120m) with
        {
            Nome = "Rata divano",
            NumeroOccorrenze = 12,
        });

        Oggi(new DateOnly(2029, 1, 1));
        var esecuzione = await casa.EseguiAsync();
        var ancora = await casa.EseguiAsync();

        Assert.Equal(12, esecuzione.MovimentiCreati);
        Assert.Equal(0, ancora.MovimentiCreati);
        var dopo = await casa.RicorrenzaAsync(rata.Id);
        Assert.True(dopo.Conclusa);
        Assert.Null(dopo.ProssimaData);
        Assert.Empty(dopo.ProssimeDate);
        Assert.Equal(12, dopo.OccorrenzeGenerate);
    }

    [Fact]
    public async Task Fine_e_numero_di_occorrenze_insieme_rispondono_400()
    {
        var casa = await NuovaCasaAsync();

        var risposta = await casa.Client.PostAsync(casa.Ricorrenze(), casa.Affitto(Gennaio5) with
        {
            DataFine = new DateOnly(2027, 12, 31),
            NumeroOccorrenze = 12,
        });

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Dati_del_movimento_non_validi_rispondono_400_come_per_un_movimento()
    {
        var casa = await NuovaCasaAsync();

        var categoriaDiEntrata = await casa.Client.PostAsync(casa.Ricorrenze(), casa.Affitto(Gennaio5) with
        {
            CategoriaId = casa.Categoria("Stipendio"),
        });
        var importoZero = await casa.Client.PostAsync(casa.Ricorrenze(), casa.Affitto(Gennaio5, 0m));
        var girocontoSenzaDestinazione = await casa.Client.PostAsync(casa.Ricorrenze(), casa.Affitto(Gennaio5) with
        {
            Tipo = TipoMovimento.Giroconto,
            CategoriaId = null,
        });
        var intervalloFuori = await casa.Client.PostAsync(casa.Ricorrenze(), casa.Affitto(Gennaio5) with { Intervallo = 53 });

        Assert.Equal(HttpStatusCode.BadRequest, categoriaDiEntrata.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, importoZero.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, girocontoSenzaDestinazione.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, intervalloFuori.StatusCode);
    }

    [Fact]
    public async Task Nome_duplicato_senza_distinzione_di_maiuscole_risponde_409()
    {
        var casa = await NuovaCasaAsync();
        await casa.CreaRicorrenzaAsync(casa.Affitto(Gennaio5));

        var risposta = await casa.Client.PostAsync(casa.Ricorrenze(), casa.Affitto(Gennaio5) with { Nome = "AFFITTO" });

        Assert.Equal(HttpStatusCode.Conflict, risposta.StatusCode);
    }

    [Fact]
    public async Task Nuova_ricorrenza_con_categoria_disattivata_risponde_400()
    {
        var casa = await NuovaCasaAsync();
        var animali = await casa.Client.CreaCategoriaAsync("Animali");
        await casa.CreaAsync(new MovimentoRichiesta(TipoMovimento.Uscita, Gennaio5, 30m, animali.Id, casa.Conto));
        (await casa.Client.Http.DeleteAsync($"{casa.Client.Categorie}/{animali.Id}")).EnsureSuccessStatusCode();

        var risposta = await casa.Client.PostAsync(casa.Ricorrenze(), casa.Affitto(Gennaio5) with
        {
            Nome = "Veterinario",
            CategoriaId = animali.Id,
        });

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Elenco_mostra_le_ricorrenze_attive_e_su_richiesta_le_sospese()
    {
        var casa = await NuovaCasaAsync();
        var affitto = await casa.CreaRicorrenzaAsync(casa.Affitto(Gennaio5));
        var palestra = await casa.CreaRicorrenzaAsync(casa.Affitto(Gennaio5, 40m) with { Nome = "Palestra", CategoriaId = casa.Categoria("Svago") });
        (await casa.AzioneAsync(palestra.Id, "sospendi")).EnsureSuccessStatusCode();

        var attive = await casa.Client.Http.GetFromJsonAsync<List<RicorrenzaDto>>(casa.Ricorrenze(), ClientAnagrafiche.Json);
        var tutte = await casa.Client.Http.GetFromJsonAsync<List<RicorrenzaDto>>($"{casa.Ricorrenze()}?includiInattive=true", ClientAnagrafiche.Json);

        Assert.Equal([affitto.Id], attive!.Select(r => r.Id));
        Assert.Equal([affitto.Id, palestra.Id], tutte!.Select(r => r.Id));
    }

    [Fact]
    public async Task Aumento_dell_affitto_vale_solo_per_le_occorrenze_future()
    {
        var casa = await NuovaCasaAsync();
        var affitto = await casa.CreaRicorrenzaAsync(casa.Affitto(Gennaio5));
        Oggi(new DateOnly(2027, 1, 10));
        await casa.EseguiAsync();

        var modifica = await casa.Client.PutAsync($"{casa.Ricorrenze()}/{affitto.Id}", casa.Affitto(Gennaio5, 780m));
        Oggi(new DateOnly(2027, 2, 10));
        await casa.EseguiAsync();

        Assert.Equal(HttpStatusCode.OK, modifica.StatusCode);
        Assert.Equal(750m, Assert.Single((await casa.MeseAsync(2027, 1)).Movimenti).Importo);
        Assert.Equal(780m, Assert.Single((await casa.MeseAsync(2027, 2)).Movimenti).Importo);
    }

    [Fact]
    public async Task Nuova_regola_con_inizio_prima_dell_ultima_occorrenza_registrata_risponde_400()
    {
        var casa = await NuovaCasaAsync();
        var affitto = await casa.CreaRicorrenzaAsync(casa.Affitto(Gennaio5));
        Oggi(new DateOnly(2027, 2, 10));
        await casa.EseguiAsync();

        var indietro = await casa.Client.PutAsync($"{casa.Ricorrenze()}/{affitto.Id}", casa.Affitto(new DateOnly(2027, 2, 1)));
        var avanti = await casa.Client.PutAsync($"{casa.Ricorrenze()}/{affitto.Id}", casa.Affitto(new DateOnly(2027, 2, 28)));

        Assert.Equal(HttpStatusCode.BadRequest, indietro.StatusCode);
        Assert.Equal(HttpStatusCode.OK, avanti.StatusCode);
        var dopo = (await avanti.Content.ReadFromJsonAsync<RicorrenzaDto>(ClientAnagrafiche.Json))!;
        Assert.Equal([new DateOnly(2027, 2, 28), new DateOnly(2027, 3, 28), new DateOnly(2027, 4, 28)], dopo.ProssimeDate);
        Assert.Equal(2, dopo.OccorrenzeGenerate);
    }

    [Fact]
    public async Task Salta_prossima_occorrenza_non_registra_nulla_per_quel_mese()
    {
        var casa = await NuovaCasaAsync();
        var palestra = await casa.CreaRicorrenzaAsync(casa.Affitto(new DateOnly(2027, 8, 1), 40m) with { Nome = "Palestra" });

        var risposta = await casa.AzioneAsync(palestra.Id, "salta");
        Oggi(new DateOnly(2027, 8, 20));
        var esecuzione = await casa.EseguiAsync();

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var dopo = (await risposta.Content.ReadFromJsonAsync<RicorrenzaDto>(ClientAnagrafiche.Json))!;
        Assert.Equal(new DateOnly(2027, 9, 1), dopo.ProssimaData);
        Assert.Equal(0, esecuzione.MovimentiCreati);
        Assert.Empty((await casa.MeseAsync(2027, 8)).Movimenti);
    }

    [Fact]
    public async Task Rata_saltata_si_aggiunge_in_coda()
    {
        var casa = await NuovaCasaAsync();
        var rata = await casa.CreaRicorrenzaAsync(casa.Affitto(new DateOnly(2027, 2, 15), 120m) with
        {
            Nome = "Rata divano",
            NumeroOccorrenze = 12,
        });

        (await casa.AzioneAsync(rata.Id, "salta")).EnsureSuccessStatusCode();
        Oggi(new DateOnly(2029, 1, 1));
        var esecuzione = await casa.EseguiAsync();

        Assert.Equal(12, esecuzione.MovimentiCreati);
        var date = await ConDbAsync(db => db.Movimenti.IgnoreQueryFilters()
            .Where(m => m.MovimentoRicorrenteId == rata.Id)
            .Select(m => m.Data)
            .ToListAsync());
        Assert.Equal(new DateOnly(2027, 3, 15), date.Min());
        Assert.Equal(new DateOnly(2028, 2, 15), date.Max());
    }

    [Fact]
    public async Task Riattivazione_ripartendo_da_oggi_non_registra_i_mesi_di_sospensione()
    {
        var casa = await NuovaCasaAsync();
        var palestra = await casa.CreaRicorrenzaAsync(casa.Affitto(new DateOnly(2027, 1, 1), 40m) with { Nome = "Palestra" });
        Oggi(new DateOnly(2027, 2, 15));
        await casa.EseguiAsync();
        (await casa.AzioneAsync(palestra.Id, "sospendi")).EnsureSuccessStatusCode();

        Oggi(new DateOnly(2027, 6, 10));
        var sospesa = await casa.RicorrenzaAsync(palestra.Id);
        var sospesaEsecuzione = await casa.EseguiAsync();
        var risposta = await casa.AzioneAsync(palestra.Id, "riattiva", new RiattivazioneRichiesta(ArretratiRiattivazione.Salta));
        var esecuzione = await casa.EseguiAsync();

        Assert.False(sospesa.Attiva);
        Assert.Equal(4, sospesa.Arretrati);
        Assert.Equal(0, sospesaEsecuzione.MovimentiCreati);
        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var dopo = (await risposta.Content.ReadFromJsonAsync<RicorrenzaDto>(ClientAnagrafiche.Json))!;
        Assert.True(dopo.Attiva);
        Assert.Equal(new DateOnly(2027, 7, 1), dopo.ProssimaData);
        Assert.Equal(0, esecuzione.MovimentiCreati);
        Assert.Equal(2, dopo.OccorrenzeGenerate);
    }

    [Fact]
    public async Task Riattivazione_registrando_gli_arretrati_li_genera_subito()
    {
        var casa = await NuovaCasaAsync();
        var palestra = await casa.CreaRicorrenzaAsync(casa.Affitto(new DateOnly(2027, 1, 1), 40m) with { Nome = "Palestra" });
        (await casa.AzioneAsync(palestra.Id, "sospendi")).EnsureSuccessStatusCode();
        Oggi(new DateOnly(2027, 3, 10));

        var risposta = await casa.AzioneAsync(palestra.Id, "riattiva", new RiattivazioneRichiesta(ArretratiRiattivazione.Registra));
        var senzaScelta = await casa.AzioneAsync(palestra.Id, "riattiva", new { });

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var dopo = (await risposta.Content.ReadFromJsonAsync<RicorrenzaDto>(ClientAnagrafiche.Json))!;
        Assert.Equal(3, dopo.OccorrenzeGenerate);
        Assert.Equal(new DateOnly(2027, 4, 1), dopo.ProssimaData);
        Assert.Equal(HttpStatusCode.BadRequest, senzaScelta.StatusCode);
    }

    [Fact]
    public async Task Eliminazione_di_una_ricorrenza_usata_la_disattiva_e_i_movimenti_restano()
    {
        var casa = await NuovaCasaAsync();
        var affitto = await casa.CreaRicorrenzaAsync(casa.Affitto(Gennaio5));
        Oggi(new DateOnly(2027, 1, 10));
        await casa.EseguiAsync();

        var risposta = await casa.Client.Http.DeleteAsync($"{casa.Ricorrenze()}/{affitto.Id}");

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.False((await casa.RicorrenzaAsync(affitto.Id)).Attiva);
        Assert.Single((await casa.MeseAsync(2027, 1)).Movimenti);
    }

    [Fact]
    public async Task Eliminazione_di_una_ricorrenza_mai_usata_la_cancella()
    {
        var casa = await NuovaCasaAsync();
        var affitto = await casa.CreaRicorrenzaAsync(casa.Affitto(Gennaio5));

        var risposta = await casa.Client.Http.DeleteAsync($"{casa.Ricorrenze()}/{affitto.Id}");

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await casa.Client.Http.GetAsync($"{casa.Ricorrenze()}/{affitto.Id}")).StatusCode);
    }
}
