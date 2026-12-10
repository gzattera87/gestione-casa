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
    public async Task Creazione_modalita()
    {
        var client = await NuovoUtenteAsync();

        var satispay = await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Satispay", TipoModalita.PortafoglioDigitale));

        Assert.True(satispay.Id > 0);
        Assert.True(satispay.Attiva);
        Assert.False(satispay.Predefinita);
        Assert.Null(satispay.ContoId);
    }

    // Scenario "Saldo iniziale non più accettato": i campi rimossi sono ignorati e non tornano nella risposta.
    [Fact]
    public async Task Saldo_iniziale_inviato_e_ignorato()
    {
        var client = await NuovoUtenteAsync();

        var risposta = await client.Http.PostAsJsonAsync(client.Modalita, new
        {
            nome = "Conto BancaX",
            tipo = "Conto",
            saldoIniziale = 1250.00m,
            dataSaldoIniziale = "2027-01-01",
        });

        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        var json = await risposta.Content.ReadAsStringAsync();
        Assert.DoesNotContain("saldoIniziale", json);
        Assert.DoesNotContain("dataSaldoIniziale", json);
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
        var conto = await client.CreaContoAsync("Conto BancaX", client.UtenteId);

        var bancomat = await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Bancomat Mario", TipoModalita.Carta, ContoId: conto.Id));

        Assert.Equal(conto.Id, bancomat.ContoId);
        Assert.Equal("Conto BancaX", bancomat.ContoNome);
        Assert.Equal(client.UtenteId, bancomat.IntestatarioUnicoContoId);
    }

    [Fact]
    public async Task Conto_collegato_per_tipi_diversi_da_Carta()
    {
        var client = await NuovoUtenteAsync();
        var conto = await client.CreaContoAsync("Conto Anna");

        var satispay = await client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Satispay", TipoModalita.PortafoglioDigitale, ContoId: conto.Id));

        Assert.Equal(conto.Id, satispay.ContoId);
        Assert.Null(satispay.IntestatarioUnicoContoId);
    }

    [Fact]
    public async Task Conto_inesistente_risponde_400()
    {
        var client = await NuovoUtenteAsync();

        var risposta = await client.PostAsync(client.Modalita, new ModalitaPagamentoRichiesta("Carta", TipoModalita.Carta, ContoId: int.MaxValue));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        var problema = await risposta.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ValidationProblemDetails>();
        Assert.Contains("contoId", problema!.Errors.Keys);
    }

    [Fact]
    public async Task Cambio_di_tipo_con_conto_collegato_e_ammesso()
    {
        var client = await NuovoUtenteAsync();
        var conto = (await client.ModalitaAsync()).Single(m => m.Tipo == TipoModalita.Conto);

        var risposta = await client.PutAsync($"{client.Modalita}/{conto.Id}",
            new ModalitaPagamentoRichiesta(conto.Nome, TipoModalita.Altro, ContoId: conto.ContoId));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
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

    [Fact]
    public async Task Utilizzabile_per_le_entrate_dipende_da_chi_consulta()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var anna = await NuovoUtenteAsync("Anna");
        await ConDbAsync(async db =>
        {
            db.MembriAbitazione.Add(new MembroAbitazione
            {
                AbitazioneId = mario.AbitazioneId,
                UtenteId = anna.UtenteId,
                Ruolo = RuoloAbitazione.Membro,
            });
            return await db.SaveChangesAsync();
        });
        var annaInCasa = await ClientAnagrafiche.PerAbitazioneAsync(anna.Http, mario.AbitazioneId);

        var personale = await mario.CreaContoAsync("Conto Mario", mario.UtenteId);
        var cointestato = await mario.CreaContoAsync("Conto famiglia", mario.UtenteId, anna.UtenteId);
        var comune = await mario.CreaContoAsync("Conto comune");
        await mario.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Su personale", TipoModalita.Conto, ContoId: personale.Id));
        await mario.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Su cointestato", TipoModalita.Conto, ContoId: cointestato.Id));
        // Con un conto il titolare non conta.
        await mario.CreaModalitaAsync(new ModalitaPagamentoRichiesta(
            "Su comune", TipoModalita.Conto, TitolareUtenteId: mario.UtenteId, ContoId: comune.Id));
        await mario.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Di Mario", TipoModalita.Contanti, TitolareUtenteId: mario.UtenteId));
        var senza = await mario.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Di nessuno", TipoModalita.Contanti));

        string[] nomi = ["Su personale", "Su cointestato", "Su comune", "Di Mario", "Di nessuno"];
        async Task<List<string>> UtilizzabiliAsync(ClientAnagrafiche client) =>
            (await client.ModalitaAsync()).Where(m => m.UtilizzabilePerEntrate && nomi.Contains(m.Nome))
                .Select(m => m.Nome).Order().ToList();

        Assert.Equal(nomi.Order(), await UtilizzabiliAsync(mario));
        Assert.Equal(new[] { "Di nessuno", "Su cointestato", "Su comune" }, await UtilizzabiliAsync(annaInCasa));
        Assert.True(senza.UtilizzabilePerEntrate);
        var dettaglio = await annaInCasa.Http.GetFromJsonAsync<ModalitaPagamentoDto>(
            $"{annaInCasa.Modalita}/{senza.Id}", ClientAnagrafiche.Json);
        Assert.True(dettaglio!.UtilizzabilePerEntrate);
    }
}
