using System.Net;
using System.Net.Http.Json;
using Casa.Api.Abitazioni;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.Abitazioni;

public abstract class AbitazioniTestBase(DatabaseFixture database) : MovimentiTestBase(database)
{
    protected static string Url(int abitazioneId, string risorsa = "") =>
        $"/api/v1/abitazioni/{abitazioneId}{(risorsa.Length > 0 ? "/" + risorsa : "")}";

    protected Task<ClientAnagrafiche> NuovoUtenteAsync(string nome) =>
        ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid(), nome: nome));

    protected static async Task<InvitoDto> InvitaAsync(ClientAnagrafiche admin, int abitazioneId, RuoloAbitazione ruolo = RuoloAbitazione.Membro)
    {
        var risposta = await admin.PostAsync(Url(abitazioneId, "inviti"), new InvitoRichiesta(ruolo));
        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        return (await risposta.Content.ReadFromJsonAsync<InvitoDto>(ClientAnagrafiche.Json))!;
    }

    protected static string Codice(InvitoDto invito) => invito.Link[(invito.Link.LastIndexOf('/') + 1)..];

    protected static Task<HttpResponseMessage> AccettaAsync(ClientAnagrafiche utente, InvitoDto invito) =>
        utente.Http.PostAsync($"/api/v1/inviti/{Codice(invito)}/accetta", null);

    /// <summary>L'Amministratore invita l'ospite, che accetta.</summary>
    protected static async Task EntraAsync(ClientAnagrafiche admin, int abitazioneId, ClientAnagrafiche ospite, RuoloAbitazione ruolo = RuoloAbitazione.Membro)
    {
        var risposta = await AccettaAsync(ospite, await InvitaAsync(admin, abitazioneId, ruolo));
        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
    }

    protected static async Task<List<MembroDto>> MembriAsync(ClientAnagrafiche utente, int abitazioneId) =>
        (await utente.Http.GetFromJsonAsync<List<MembroDto>>(Url(abitazioneId, "membri"), ClientAnagrafiche.Json))!;

    protected static async Task<int> MembroIdAsync(ClientAnagrafiche chiede, int abitazioneId, ClientAnagrafiche di) =>
        (await MembriAsync(chiede, abitazioneId)).Single(m => m.UtenteId == di.UtenteId).Id;

    protected static async Task<MeTests.MeRisposta> MeAsync(ClientAnagrafiche utente) =>
        (await utente.Http.GetFromJsonAsync<MeTests.MeRisposta>("/api/v1/me"))!;

    /// <summary>Modifica diretta di un invito, fuori dalle API (es. per farlo scadere).</summary>
    protected Task<int> AggiornaInvitoAsync(InvitoDto invito, DateTimeOffset scadeIl) =>
        ConDbAsync(db => db.InvitiAbitazione.IgnoreQueryFilters()
            .Where(i => i.Id == invito.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.ScadeIl, scadeIl)));
}
