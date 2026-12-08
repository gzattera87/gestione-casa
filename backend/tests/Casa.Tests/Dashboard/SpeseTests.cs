using System.Net;
using System.Net.Http.Json;
using Casa.Api.Anagrafiche;
using Casa.Api.Dashboard;
using Casa.Api.Movimenti;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Bollette;
using Casa.Tests.Infrastruttura;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.Dashboard;

// 1.2–1.4 — Spesa mensile per categoria, confronto con l'anno precedente, spesa per membro
public sealed class SpeseTests(DatabaseFixture database) : DashboardTestBase(database)
{
    [Fact]
    public async Task Uscite_di_gennaio_escludono_entrate_e_giroconti()
    {
        var casa = await NuovaCasaAsync();
        await casa.UscitaAsync(300m, Gennaio10, "Spesa alimentare");
        await casa.UscitaAsync(118.60m, new DateOnly(2027, 1, 18), "Utenze");
        await casa.EntrataAsync(2000m, Gennaio10);
        await casa.GirocontoAsync(500m, Gennaio10, casa.Conto, casa.Contanti);

        var spese = await casa.SpeseAsync(2027);

        Assert.Equal(2027, spese.Anno);
        Assert.Equal(12, spese.Mesi.Count);
        var gennaio = spese.Mesi[0];
        Assert.Equal(1, gennaio.Mese);
        Assert.Equal(418.60m, gennaio.Totale);
        Assert.Equal(2, gennaio.Categorie.Count);
        Assert.Equal(300m, gennaio.Categorie.Single(c => c.CategoriaId == casa.Categoria("Spesa alimentare")).Importo);
        Assert.Equal(118.60m, gennaio.Categorie.Single(c => c.CategoriaId == casa.Categoria("Utenze")).Importo);
        Assert.Equal(418.60m, spese.Totale);
        Assert.Equal(["Spesa alimentare", "Utenze"], spese.Categorie.Select(c => c.Nome));
    }

    [Fact]
    public async Task Mese_senza_movimenti_vale_zero()
    {
        var casa = await NuovaCasaAsync();
        await casa.UscitaAsync(50m, Gennaio10);

        var spese = await casa.SpeseAsync(2027);

        Assert.Equal(Enumerable.Range(1, 12), spese.Mesi.Select(m => m.Mese));
        var marzo = spese.Mesi[2];
        Assert.Equal(0m, marzo.Totale);
        Assert.Empty(marzo.Categorie);
    }

    [Fact]
    public async Task Categoria_disattivata_compare_con_il_suo_nome()
    {
        var casa = await NuovaCasaAsync();
        var palestra = await casa.Client.CreaCategoriaAsync("Palestra");
        await casa.CreaAsync(new MovimentoRichiesta(TipoMovimento.Uscita, new DateOnly(2027, 2, 5), 45m, palestra.Id, casa.Conto));
        (await casa.Client.PutAsync($"{casa.Client.Categorie}/{palestra.Id}",
            new CategoriaRichiesta("Palestra", TipoMovimento.Uscita, Attiva: false))).EnsureSuccessStatusCode();

        var spese = await casa.SpeseAsync(2027);

        var categoria = Assert.Single(spese.Categorie);
        Assert.Equal("Palestra", categoria.Nome);
        Assert.False(categoria.Attiva);
        Assert.Equal(45m, Assert.Single(spese.Mesi[1].Categorie).Importo);
    }

    [Fact]
    public async Task Bolletta_pagata_conta_nel_mese_del_pagamento()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();
        var bolletta = await casa.CreaBollettaAsync(BollettaLuce(luce.Id));
        (await casa.PagaAsync(bolletta.Id, Gennaio18, casa.Conto)).EnsureSuccessStatusCode();

        var spese2027 = await casa.SpeseAsync(2027);
        var spese2026 = await casa.SpeseAsync(2026);

        var gennaio = spese2027.Mesi[0];
        Assert.Equal(118.60m, gennaio.Totale);
        Assert.Equal(casa.Categoria("Utenze"), Assert.Single(gennaio.Categorie).CategoriaId);
        Assert.Equal(0m, spese2026.Totale);
    }

    [Fact]
    public async Task Senza_anno_usa_l_anno_corrente()
    {
        var casa = await NuovaCasaAsync();

        var spese = await casa.Client.Http.GetFromJsonAsync<SpeseAnnoDto>(casa.Dashboard("spese"), ClientAnagrafiche.Json);

        Assert.Equal(DateTime.UtcNow.Year, spese!.Anno);
        Assert.Equal(12, spese.Mesi.Count);
    }

    [Theory]
    [InlineData("spese", "?anno=1850")]
    [InlineData("spese", "?anno=2101")]
    [InlineData("utenze", "?anno=1850")]
    public async Task Anno_non_valido_risponde_400(string risorsa, string query)
    {
        var casa = await NuovaCasaAsync();

        var risposta = await casa.Client.Http.GetAsync(casa.Dashboard(risorsa) + query);

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        var problema = await risposta.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("anno", problema!.Errors.Keys);
    }

    [Fact]
    public async Task Confronto_mensile_con_l_anno_precedente()
    {
        var casa = await NuovaCasaAsync();
        await casa.UscitaAsync(380m, new DateOnly(2026, 1, 15));
        await casa.UscitaAsync(20m, new DateOnly(2026, 6, 1));
        await casa.UscitaAsync(418.60m, Gennaio10);
        await casa.UscitaAsync(999m, new DateOnly(2025, 1, 15));

        var spese = await casa.SpeseAsync(2027);

        Assert.Equal(418.60m, spese.Mesi[0].Totale);
        Assert.Equal(380m, spese.Mesi[0].TotaleAnnoPrecedente);
        Assert.Equal(0m, spese.Mesi[5].Totale);
        Assert.Equal(20m, spese.Mesi[5].TotaleAnnoPrecedente);
        Assert.Equal(418.60m, spese.Totale);
        Assert.Equal(400m, spese.TotaleAnnoPrecedente);
        // L'anno precedente porta solo il totale, non il dettaglio per categoria.
        Assert.Empty(spese.Mesi[5].Categorie);
    }

    [Fact]
    public async Task Spesa_per_membro_in_ordine_decrescente()
    {
        var casa = await NuovaCasaAsync("Mario");
        var anna = await AggiungiMembroAsync(casa, "Anna");
        await casa.UscitaAsync(7000m, Gennaio10);
        (await anna.PostAsync(casa.Movimenti, new MovimentoRichiesta(
            TipoMovimento.Uscita, Gennaio10, 5600m, casa.Categoria("Casa"), casa.Conto))).EnsureSuccessStatusCode();
        await casa.UscitaAsync(1m, new DateOnly(2026, 12, 31));

        var spese = await casa.SpeseAsync(2027);

        Assert.Equal(["Mario", "Anna"], spese.Membri.Select(m => m.Nome));
        Assert.Equal([7000m, 5600m], spese.Membri.Select(m => m.Totale));
        Assert.All(spese.Membri, m => Assert.True(m.MembroAttuale));
        Assert.Equal(anna.UtenteId, spese.Membri[1].UtenteId);
    }

    [Fact]
    public async Task Ex_membro_compare_con_le_uscite_registrate()
    {
        var casa = await NuovaCasaAsync("Mario");
        var luca = await AggiungiMembroAsync(casa, "Luca");
        (await luca.PostAsync(casa.Movimenti, new MovimentoRichiesta(
            TipoMovimento.Uscita, new DateOnly(2027, 2, 3), 80m, casa.Categoria("Trasporti"), casa.Conto))).EnsureSuccessStatusCode();
        await ConDbAsync(db => db.MembriAbitazione
            .Where(m => m.AbitazioneId == casa.Client.AbitazioneId && m.UtenteId == luca.UtenteId)
            .ExecuteDeleteAsync());

        var spese = await casa.SpeseAsync(2027);

        var exMembro = Assert.Single(spese.Membri);
        Assert.Equal("Luca", exMembro.Nome);
        Assert.False(exMembro.MembroAttuale);
        Assert.Equal(80m, exMembro.Totale);
    }
}
