using System.Net;
using System.Net.Http.Json;
using Casa.Api.Anagrafiche;
using Casa.Domain;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.Anagrafiche;

public sealed class ModalitaPagamentoTests(DatabaseFixture database) : ApiTestBase(database)
{
    private Task<ClientAnagrafiche> NuovoUtenteAsync(string nome = "Mario Rossi") =>
        ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid(), nome: nome));

    [Fact]
    public async Task Creazione_con_saldo_iniziale()
    {
        var client = await NuovoUtenteAsync();

        var conto = await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta(
            "Conto BancaX", TipoModalita.Conto, SaldoIniziale: 1250.00m, DataSaldoIniziale: new DateOnly(2027, 1, 1)));

        Assert.True(conto.Id > 0);
        Assert.True(conto.Attiva);
        Assert.False(conto.Predefinita);
        Assert.Equal(1250.00m, conto.SaldoIniziale);
        Assert.Equal(new DateOnly(2027, 1, 1), conto.DataSaldoIniziale);
    }

    [Fact]
    public async Task Saldo_iniziale_negativo_e_ammesso()
    {
        var client = await NuovoUtenteAsync();

        var conto = await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Conto in rosso", TipoModalita.Conto, SaldoIniziale: -300.50m));

        Assert.Equal(-300.50m, conto.SaldoIniziale);
    }

    // 4.1 — Duplicato nome → 409
    [Fact]
    public async Task Nome_duplicato_risponde_409()
    {
        var client = await NuovoUtenteAsync();

        var risposta = await client.PostAsync(client.Modalita, new ModalitaPagamentoRichiesta("CONTANTI", TipoModalita.Altro));

        Assert.Equal(HttpStatusCode.Conflict, risposta.StatusCode);
    }

    // 4.2 — Una sola predefinita dopo cambi ripetuti
    [Fact]
    public async Task Una_sola_predefinita_dopo_cambi_ripetuti()
    {
        var client = await NuovoUtenteAsync();
        var satispay = await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Satispay", TipoModalita.PortafoglioDigitale));
        var conto = (await client.ModalitaAsync()).Single(m => m.Nome == "Conto corrente");

        foreach (var id in new[] { satispay.Id, conto.Id, satispay.Id, satispay.Id })
        {
            var risposta = await client.Http.PostAsync($"{client.Modalita}/{id}/predefinita", null);
            Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        }

        var predefinite = (await client.ModalitaAsync()).Where(m => m.Predefinita).ToList();
        Assert.Equal(satispay.Id, Assert.Single(predefinite).Id);
    }

    [Fact]
    public async Task Cambi_concorrenti_lasciano_una_sola_predefinita()
    {
        var client = await NuovoUtenteAsync();
        var ids = new List<int>();
        for (var i = 0; i < 4; i++)
        {
            ids.Add((await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta($"Carta {i}", TipoModalita.Carta))).Id);
        }

        await Task.WhenAll(ids.Select(id => client.Http.PostAsync($"{client.Modalita}/{id}/predefinita", null)));

        var predefinite = await ConDbAsync(db => db.ModalitaPagamento.IgnoreQueryFilters()
            .CountAsync(m => m.AbitazioneId == client.AbitazioneId && m.Predefinita));
        Assert.Equal(1, predefinite);
    }

    [Fact]
    public async Task Eliminare_la_predefinita_mai_usata_la_cancella()
    {
        var client = await NuovoUtenteAsync();
        var conto = (await client.ModalitaAsync()).Single(m => m.Predefinita);

        var risposta = await client.Http.DeleteAsync($"{client.Modalita}/{conto.Id}");

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.DoesNotContain(await client.ModalitaAsync("?includiInattive=true"), m => m.Id == conto.Id);
    }

    [Fact]
    public async Task Modalita_disattivata_non_puo_essere_predefinita()
    {
        var client = await NuovoUtenteAsync();
        var carta = await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Carta", TipoModalita.Carta));
        await client.PutAsync($"{client.Modalita}/{carta.Id}", new ModalitaPagamentoRichiesta("Carta", TipoModalita.Carta, Attiva: false));

        var risposta = await client.Http.PostAsync($"{client.Modalita}/{carta.Id}/predefinita", null);

        Assert.Equal(HttpStatusCode.Conflict, risposta.StatusCode);
    }

    [Fact]
    public async Task Carta_collegata_a_un_conto()
    {
        var client = await NuovoUtenteAsync();
        var conto = await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Conto BancaX", TipoModalita.Conto));

        var carta = await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Carta di credito", TipoModalita.Carta, ContoAddebitoId: conto.Id));

        Assert.Equal(conto.Id, carta.ContoAddebitoId);
    }

    // 4.3 — Carta collegata a non-conto → 400
    [Fact]
    public async Task Carta_collegata_a_una_modalita_non_Conto_risponde_400()
    {
        var client = await NuovoUtenteAsync();
        var contanti = (await client.ModalitaAsync()).Single(m => m.Tipo == TipoModalita.Contanti);

        var risposta = await client.PostAsync(client.Modalita, new ModalitaPagamentoRichiesta("Carta", TipoModalita.Carta, ContoAddebitoId: contanti.Id));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Conto_di_addebito_su_una_modalita_non_Carta_risponde_400()
    {
        var client = await NuovoUtenteAsync();
        var conto = (await client.ModalitaAsync()).Single(m => m.Tipo == TipoModalita.Conto);

        var risposta = await client.PostAsync(client.Modalita, new ModalitaPagamentoRichiesta("Satispay", TipoModalita.PortafoglioDigitale, ContoAddebitoId: conto.Id));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Conto_collegato_a_carte_non_cambia_tipo()
    {
        var client = await NuovoUtenteAsync();
        var conto = (await client.ModalitaAsync()).Single(m => m.Tipo == TipoModalita.Conto);
        await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Carta", TipoModalita.Carta, ContoAddebitoId: conto.Id));

        var risposta = await client.PutAsync($"{client.Modalita}/{conto.Id}", new ModalitaPagamentoRichiesta(conto.Nome, TipoModalita.Altro));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Titolare_membro_e_mostrato_a_tutti()
    {
        var anna = await NuovoUtenteAsync("Anna");

        var satispay = await anna.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Satispay Anna", TipoModalita.PortafoglioDigitale, TitolareUtenteId: anna.UtenteId));

        Assert.Equal(anna.UtenteId, satispay.TitolareUtenteId);
        Assert.Equal("Anna", satispay.TitolareNome);
    }

    // 4.6 — Titolare non membro → 400
    [Fact]
    public async Task Titolare_non_membro_risponde_400()
    {
        var anna = await NuovoUtenteAsync("Anna");
        var mario = await NuovoUtenteAsync("Mario");

        var risposta = await anna.PostAsync(anna.Modalita, new ModalitaPagamentoRichiesta("Carta di Mario", TipoModalita.Carta, TitolareUtenteId: mario.UtenteId));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        var problema = await risposta.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ValidationProblemDetails>();
        Assert.Contains("titolareUtenteId", problema!.Errors.Keys);
    }
}
