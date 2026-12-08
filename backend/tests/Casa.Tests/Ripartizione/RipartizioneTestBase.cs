using System.Net;
using System.Net.Http.Json;
using Casa.Api.Anagrafiche;
using Casa.Api.Movimenti;
using Casa.Api.Ripartizione;
using Casa.Domain;
using Casa.Tests.Abitazioni;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;

namespace Casa.Tests.Ripartizione;

public abstract class RipartizioneTestBase(DatabaseFixture database) : AbitazioniTestBase(database)
{
    protected static readonly DateOnly Gennaio1 = new(2027, 1, 1);

    protected static string Ripartizione(int abitazioneId, string risorsa = "") =>
        Url(abitazioneId, "ripartizione" + (risorsa.Length > 0 ? "/" + risorsa : ""));

    protected static async Task<ImpostazioniRipartizioneDto> ImpostazioniAsync(ClientAnagrafiche utente, int abitazioneId) =>
        (await utente.Http.GetFromJsonAsync<ImpostazioniRipartizioneDto>(Ripartizione(abitazioneId), ClientAnagrafiche.Json))!;

    protected static Task<HttpResponseMessage> ImpostaAsync(
        ClientAnagrafiche utente, int abitazioneId, bool attiva, DateOnly? dal, params PesoRichiesta[] quote) =>
        utente.PutAsync(Ripartizione(abitazioneId), new ImpostazioniRipartizioneRichiesta(attiva, dal, [.. quote]));

    /// <summary>Attiva la ripartizione dal 01/01/2027 (con i pesi indicati, o 1 per tutti).</summary>
    protected static async Task<ImpostazioniRipartizioneDto> AttivaAsync(
        ClientAnagrafiche admin, int abitazioneId, params PesoRichiesta[] quote)
    {
        var risposta = await ImpostaAsync(admin, abitazioneId, true, Gennaio1, quote);
        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        return (await risposta.Content.ReadFromJsonAsync<ImpostazioniRipartizioneDto>(ClientAnagrafiche.Json))!;
    }

    protected static async Task<SaldiRipartizioneDto> SaldiAsync(ClientAnagrafiche utente, int abitazioneId, string query = "") =>
        (await utente.Http.GetFromJsonAsync<SaldiRipartizioneDto>(Ripartizione(abitazioneId, "saldi" + query), ClientAnagrafiche.Json))!;

    protected static Task<HttpResponseMessage> RegolaAsync(ClientAnagrafiche utente, int abitazioneId, RegolamentoRichiesta richiesta) =>
        utente.PostAsync(Ripartizione(abitazioneId, "regolamenti"), richiesta);

    /// <summary>Carta personale di un membro, creata dall'Amministratore.</summary>
    protected static async Task<int> CartaAsync(ClientAnagrafiche admin, int abitazioneId, ClientAnagrafiche titolare)
    {
        var client = await ClientAnagrafiche.PerAbitazioneAsync(admin.Http, abitazioneId);
        var carta = new ModalitaPagamentoRichiesta($"Carta {titolare.UtenteId}", TipoModalita.Carta, titolare.UtenteId);
        return (await client.CreaModalitaAsync(carta)).Id;
    }

    /// <summary>Uscita divisa in parti, pagata con la modalità indicata (il pagatore è il titolare).</summary>
    protected static async Task<MovimentoDto> SpesaAsync(ClientAnagrafiche utente, int abitazioneId, decimal importo, int modalita, DateOnly? data = null)
    {
        var casa = await CaricaAsync(await ClientAnagrafiche.PerAbitazioneAsync(utente.Http, abitazioneId));
        return await casa.CreaAsync(new MovimentoRichiesta(
            TipoMovimento.Uscita, data ?? new DateOnly(2027, 1, 10), importo, casa.Categoria("Spesa alimentare"), modalita));
    }

    protected static void SommaZero(SaldiRipartizioneDto saldi) => Assert.Equal(0m, saldi.Membri.Sum(m => m.Saldo));

    /// <summary>Mario (Amministratore) e Anna (Membro) nella casa di Mario.</summary>
    protected async Task<(ClientAnagrafiche Mario, ClientAnagrafiche Anna)> MarioEAnnaAsync()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var anna = await NuovoUtenteAsync("Anna");
        await EntraAsync(mario, mario.AbitazioneId, anna);
        return (mario, anna);
    }
}
