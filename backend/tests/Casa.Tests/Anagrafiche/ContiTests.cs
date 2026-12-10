using System.Net;
using System.Net.Http.Json;
using Casa.Api.Anagrafiche;
using Casa.Domain;
using Casa.Tests.Abitazioni;
using Casa.Tests.Infrastruttura;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.Anagrafiche;

// conti — Gestione conti, Intestatari del conto, Collegamento delle modalità, Ordinamento dei conti,
// Disattivazione invece di cancellazione dei conti.
public sealed class ContiTests(DatabaseFixture database) : AbitazioniTestBase(database)
{
    private static async Task<ValidationProblemDetails> ProblemaAsync(HttpResponseMessage risposta)
    {
        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        return (await risposta.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
    }

    /// <summary>Mario (Amministratore) e Anna (Membro) nella casa di Mario, con il client di Anna sulla casa di Mario.</summary>
    private async Task<(ClientAnagrafiche Mario, ClientAnagrafiche Anna)> MarioEAnnaAsync()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var anna = await NuovoUtenteAsync("Anna");
        await EntraAsync(mario, mario.AbitazioneId, anna);
        return (mario, await ClientAnagrafiche.PerAbitazioneAsync(anna.Http, mario.AbitazioneId));
    }

    // ── Gestione conti ──────────────────────────────────────────────────────────

    [Fact]
    public async Task Creazione_conto()
    {
        var client = await NuovoUtenteAsync("Mario");

        var conto = await client.CreaContoAsync(new ContoRichiesta("Conto BancaX", Istituto: "BancaX"));

        Assert.True(conto.Id > 0);
        Assert.True(conto.Attivo);
        Assert.Equal("BancaX", conto.Istituto);
        Assert.Empty(conto.Intestatari);
    }

    [Fact]
    public async Task Nome_duplicato_a_meno_di_maiuscole_risponde_409()
    {
        var client = await NuovoUtenteAsync("Mario");
        await client.CreaContoAsync("Conto BancaX");

        var risposta = await client.PostAsync(client.Conti, new ContoRichiesta("CONTO bancax"));

        Assert.Equal(HttpStatusCode.Conflict, risposta.StatusCode);
    }

    [Fact]
    public async Task Nome_mancante_risponde_400()
    {
        var client = await NuovoUtenteAsync("Mario");

        var problema = await ProblemaAsync(await client.PostAsync(client.Conti, new ContoRichiesta("  ")));

        Assert.Contains("nome", problema.Errors.Keys);
    }

    [Fact]
    public async Task Saldo_iniziale_con_data()
    {
        var client = await NuovoUtenteAsync("Mario");

        var conto = await client.CreaContoAsync(new ContoRichiesta(
            "Conto BancaX", SaldoIniziale: 1250.00m, DataSaldoIniziale: new DateOnly(2027, 1, 1)));

        Assert.Equal(1250.00m, conto.SaldoIniziale);
        Assert.Equal(new DateOnly(2027, 1, 1), conto.DataSaldoIniziale);
    }

    [Fact]
    public async Task Saldo_iniziale_negativo_e_ammesso()
    {
        var client = await NuovoUtenteAsync("Mario");

        var conto = await client.CreaContoAsync(new ContoRichiesta("Conto in rosso", SaldoIniziale: -200.00m));

        Assert.Equal(-200.00m, conto.SaldoIniziale);
    }

    [Fact]
    public async Task Saldo_iniziale_con_tre_decimali_risponde_400()
    {
        var client = await NuovoUtenteAsync("Mario");

        var problema = await ProblemaAsync(await client.PostAsync(client.Conti, new ContoRichiesta("Conto", SaldoIniziale: 10.123m)));

        Assert.Contains("saldoIniziale", problema.Errors.Keys);
    }

    [Fact]
    public async Task Modifica_conto()
    {
        var client = await NuovoUtenteAsync("Mario");
        var conto = await client.CreaContoAsync("Conto BancaX");

        var risposta = await client.PutAsync($"{client.Conti}/{conto.Id}",
            new ContoRichiesta("Conto BancaY", Istituto: "BancaY", Icona: "wallet"));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var modificato = await client.ContoAsync(conto.Id);
        Assert.Equal("Conto BancaY", modificato.Nome);
        Assert.Equal("BancaY", modificato.Istituto);
        Assert.Equal("wallet", modificato.Icona);
    }

    [Fact]
    public async Task Icona_non_valida_risponde_400()
    {
        var client = await NuovoUtenteAsync("Mario");

        var problema = await ProblemaAsync(await client.PostAsync(client.Conti, new ContoRichiesta("Conto", Icona: "Non Valida!")));

        Assert.Contains("icona", problema.Errors.Keys);
    }

    // ── Intestatari del conto ───────────────────────────────────────────────────

    [Fact]
    public async Task Conto_personale_visibile_a_tutti_i_membri()
    {
        var (mario, anna) = await MarioEAnnaAsync();

        var conto = await anna.CreaContoAsync("Conto Anna", anna.UtenteId);

        var visto = (await mario.ContiAsync()).Single(c => c.Id == conto.Id);
        Assert.Equal([(anna.UtenteId, "Anna")], visto.Intestatari.Select(i => (i.UtenteId, i.Nome)));
    }

    [Fact]
    public async Task Conto_cointestato()
    {
        var (mario, anna) = await MarioEAnnaAsync();

        var conto = await mario.CreaContoAsync("Conto famiglia", mario.UtenteId, anna.UtenteId);

        Assert.Equal(["Mario", "Anna"], conto.Intestatari.Select(i => i.Nome));
    }

    [Fact]
    public async Task Conto_comune_senza_intestatari()
    {
        var client = await NuovoUtenteAsync("Mario");

        var conto = await client.CreaContoAsync("Cassa comune");

        Assert.Empty(conto.Intestatari);
    }

    [Fact]
    public async Task Intestatario_non_membro_risponde_400()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var luca = await NuovoUtenteAsync("Luca");

        var problema = await ProblemaAsync(await mario.PostAsync(mario.Conti,
            new ContoRichiesta("Conto Luca", IntestatariUtenteIds: [luca.UtenteId])));

        Assert.Contains("intestatariUtenteIds", problema.Errors.Keys);
    }

    [Fact]
    public async Task Intestatario_ripetuto_risponde_400()
    {
        var mario = await NuovoUtenteAsync("Mario");

        var problema = await ProblemaAsync(await mario.PostAsync(mario.Conti,
            new ContoRichiesta("Conto", IntestatariUtenteIds: [mario.UtenteId, mario.UtenteId])));

        Assert.Contains("intestatariUtenteIds", problema.Errors.Keys);
    }

    [Fact]
    public async Task Modifica_sostituisce_gli_intestatari()
    {
        var (mario, anna) = await MarioEAnnaAsync();
        var conto = await mario.CreaContoAsync("Conto famiglia", mario.UtenteId, anna.UtenteId);

        var risposta = await mario.PutAsync($"{mario.Conti}/{conto.Id}",
            new ContoRichiesta("Conto famiglia", IntestatariUtenteIds: [anna.UtenteId]));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.Equal([anna.UtenteId], (await mario.ContoAsync(conto.Id)).Intestatari.Select(i => i.UtenteId));
    }

    [Fact]
    public async Task Ex_membro_resta_intestatario_e_si_conserva_in_modifica()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var luca = await NuovoUtenteAsync("Luca");
        await EntraAsync(mario, mario.AbitazioneId, luca);
        var conto = await mario.CreaContoAsync("Conto Luca", luca.UtenteId);

        Assert.Equal(HttpStatusCode.NoContent, (await luca.Http.DeleteAsync(Url(mario.AbitazioneId, "membri/me"))).StatusCode);

        Assert.Equal(["Luca"], (await mario.ContoAsync(conto.Id)).Intestatari.Select(i => i.Nome));
        var risposta = await mario.PutAsync($"{mario.Conti}/{conto.Id}",
            new ContoRichiesta("Conto di Luca", IntestatariUtenteIds: [luca.UtenteId]));
        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.Equal([luca.UtenteId], (await mario.ContoAsync(conto.Id)).Intestatari.Select(i => i.UtenteId));
    }

    // ── Collegamento delle modalità ─────────────────────────────────────────────

    [Fact]
    public async Task Dettaglio_elenca_le_modalita_collegate()
    {
        var client = await NuovoUtenteAsync("Mario");
        var conto = await client.CreaContoAsync("Conto BancaX");
        foreach (var (nome, tipo) in new[] { ("Bancomat Mario", TipoModalita.Carta), ("Bonifico", TipoModalita.Conto), ("Carta di credito", TipoModalita.Carta) })
        {
            await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta(nome, tipo, ContoId: conto.Id));
        }

        var dettaglio = await client.ContoAsync(conto.Id);

        Assert.Equal(["Bancomat Mario", "Bonifico", "Carta di credito"], dettaglio.Modalita.Select(m => m.Nome).Order());
    }

    [Fact]
    public async Task Collegamento_a_conto_disattivato_risponde_400_salvo_se_gia_collegato()
    {
        var client = await NuovoUtenteAsync("Mario");
        var conto = await client.CreaContoAsync("Conto BancaX");
        var bancomat = await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Bancomat", TipoModalita.Carta, ContoId: conto.Id));
        await client.Http.DeleteAsync($"{client.Conti}/{conto.Id}"); // collegato: disattivato

        var nuova = await client.PostAsync(client.Modalita, new ModalitaPagamentoRichiesta("Bonifico", TipoModalita.Conto, ContoId: conto.Id));
        var giaCollegata = await client.PutAsync($"{client.Modalita}/{bancomat.Id}",
            new ModalitaPagamentoRichiesta("Bancomat Mario", TipoModalita.Carta, ContoId: conto.Id));

        Assert.Contains("contoId", (await ProblemaAsync(nuova)).Errors.Keys);
        Assert.Equal(HttpStatusCode.OK, giaCollegata.StatusCode);
    }

    // ── Ordinamento dei conti ───────────────────────────────────────────────────

    [Fact]
    public async Task Riordino_cambia_l_ordine_di_elenco_e_saldi()
    {
        var client = await NuovoUtenteAsync("Mario");
        var bancaX = await client.CreaContoAsync("Conto BancaX");
        var anna = await client.CreaContoAsync("Conto Anna");
        var iniziale = (await client.ContiAsync()).Single(c => c.Nome == "Conto corrente");

        var risposta = await client.PutAsync($"{client.Conti}/ordine",
            new List<VoceOrdine> { new(anna.Id, 0), new(bancaX.Id, 1), new(iniziale.Id, 2) });

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.Equal(["Conto Anna", "Conto BancaX", "Conto corrente"], (await client.ContiAsync()).Select(c => c.Nome));
        Assert.Equal(["Conto Anna", "Conto BancaX", "Conto corrente"], (await client.SaldiContiAsync()).Conti.Select(c => c.Nome));
    }

    [Fact]
    public async Task Nuovo_conto_va_in_fondo()
    {
        var client = await NuovoUtenteAsync("Mario");

        await client.CreaContoAsync("Zeta");
        await client.CreaContoAsync("Alfa");

        Assert.Equal(["Conto corrente", "Zeta", "Alfa"], (await client.ContiAsync()).Select(c => c.Nome));
    }

    // ── Disattivazione invece di cancellazione ─────────────────────────────────

    [Fact]
    public async Task Eliminazione_di_conto_con_modalita_lo_disattiva_e_la_modalita_resta_collegata()
    {
        var client = await NuovoUtenteAsync("Mario");
        var conto = await client.CreaContoAsync("Conto BancaX");
        var bancomat = await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Bancomat Mario", TipoModalita.Carta, ContoId: conto.Id));

        var risposta = await client.Http.DeleteAsync($"{client.Conti}/{conto.Id}");

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.False((await client.ContoAsync(conto.Id)).Attivo);
        Assert.DoesNotContain(await client.ContiAsync(), c => c.Id == conto.Id);
        Assert.Contains(await client.ContiAsync("?includiInattivi=true"), c => c.Id == conto.Id);
        Assert.DoesNotContain((await client.SaldiContiAsync()).Conti, c => c.Id == conto.Id);
        Assert.Equal(conto.Id, (await client.ModalitaAsync()).Single(m => m.Id == bancomat.Id).ContoId);
    }

    [Fact]
    public async Task Eliminazione_di_conto_senza_modalita_lo_cancella_con_gli_intestatari()
    {
        var client = await NuovoUtenteAsync("Mario");
        var conto = await client.CreaContoAsync("Conto Mario", client.UtenteId);

        var risposta = await client.Http.DeleteAsync($"{client.Conti}/{conto.Id}");

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.Http.GetAsync($"{client.Conti}/{conto.Id}")).StatusCode);
        Assert.Equal(0, await ConDbAsync(db => db.IntestatariConti.IgnoreQueryFilters().CountAsync(i => i.ContoId == conto.Id)));
    }

    [Fact]
    public async Task Riattivazione_riporta_il_conto_nei_saldi()
    {
        var casa = await NuovaCasaAsync();
        var conto = (await casa.Client.ContiAsync()).Single();
        await casa.EntrataAsync(500m, Gennaio10);
        await casa.Client.Http.DeleteAsync($"{casa.Client.Conti}/{conto.Id}");
        Assert.Empty((await casa.SaldiAsync()).Conti);

        var risposta = await casa.Client.PutAsync($"{casa.Client.Conti}/{conto.Id}", new ContoRichiesta(conto.Nome, Attivo: true));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.Equal(500m, Assert.Single((await casa.SaldiAsync()).Conti).Saldo);
    }
}
