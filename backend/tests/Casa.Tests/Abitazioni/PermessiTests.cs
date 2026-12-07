using System.Net;
using System.Net.Http.Json;
using Casa.Api.Abitazioni;
using Casa.Domain;
using Casa.Tests.Infrastruttura;

namespace Casa.Tests.Abitazioni;

// 4.1 — Membro → 403 su rinomina, inviti, gestione membri
public sealed class PermessiTests(DatabaseFixture database) : AbitazioniTestBase(database)
{
    [Fact]
    public async Task Un_Membro_riceve_403_sulle_operazioni_da_Amministratore()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var anna = await NuovoUtenteAsync("Anna");
        var casa = mario.AbitazioneId;
        await EntraAsync(mario, casa, anna);
        var membroMario = await MembroIdAsync(anna, casa, mario);

        var risposte = new Dictionary<string, HttpResponseMessage>
        {
            ["rinomina"] = await anna.PutAsync(Url(casa), new AbitazioneRichiesta("Casa di Anna")),
            ["elimina"] = await anna.Http.DeleteAsync(Url(casa)),
            ["genera invito"] = await anna.PostAsync(Url(casa, "inviti"), new InvitoRichiesta(RuoloAbitazione.Membro)),
            ["elenco inviti"] = await anna.Http.GetAsync(Url(casa, "inviti")),
            ["cambio ruolo"] = await anna.PutAsync(Url(casa, $"membri/{membroMario}"), new RuoloRichiesta(RuoloAbitazione.Membro)),
            ["rimozione"] = await anna.Http.DeleteAsync(Url(casa, $"membri/{membroMario}")),
        };

        Assert.All(risposte, r => Assert.True(r.Value.StatusCode == HttpStatusCode.Forbidden, $"{r.Key}: {r.Value.StatusCode}"));

        // Nulla è cambiato.
        var dettaglio = await mario.Http.GetFromJsonAsync<AbitazioneDto>(Url(casa), Tests.Anagrafiche.ClientAnagrafiche.Json);
        Assert.Equal("Casa mia", dettaglio!.Nome);
        Assert.Equal(2, dettaglio.NumeroMembri);
    }

    [Fact]
    public async Task Un_Membro_vede_i_membri_e_il_dettaglio()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var anna = await NuovoUtenteAsync("Anna");
        await EntraAsync(mario, mario.AbitazioneId, anna);

        var membri = await MembriAsync(anna, mario.AbitazioneId);
        var dettaglio = await anna.Http.GetFromJsonAsync<AbitazioneDto>(Url(mario.AbitazioneId), Tests.Anagrafiche.ClientAnagrafiche.Json);

        Assert.Equal(["Mario", "Anna"], membri.Select(m => m.Nome));
        Assert.Equal([RuoloAbitazione.Amministratore, RuoloAbitazione.Membro], membri.Select(m => m.Ruolo));
        Assert.True(membri.Single(m => m.Nome == "Anna").SonoIo);
        Assert.Equal(RuoloAbitazione.Membro, dettaglio!.Ruolo);
    }

    [Fact]
    public async Task L_Amministratore_rinomina_e_un_promosso_puo_invitare()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var anna = await NuovoUtenteAsync("Anna");
        var casa = mario.AbitazioneId;
        await EntraAsync(mario, casa, anna);

        var rinomina = await mario.PutAsync(Url(casa), new AbitazioneRichiesta(" Casa Milano ", "Via Roma 1"));
        Assert.Equal(HttpStatusCode.OK, rinomina.StatusCode);
        var dto = await rinomina.Content.ReadFromJsonAsync<AbitazioneDto>(Tests.Anagrafiche.ClientAnagrafiche.Json);
        Assert.Equal("Casa Milano", dto!.Nome);
        Assert.Equal("Via Roma 1", dto.Indirizzo);

        // Anna passa dal filtro del gruppo: il suo ruolo Membro finisce in cache.
        await MembriAsync(anna, casa);
        var promozione = await mario.PutAsync(
            Url(casa, $"membri/{await MembroIdAsync(mario, casa, anna)}"), new RuoloRichiesta(RuoloAbitazione.Amministratore));
        Assert.Equal(HttpStatusCode.NoContent, promozione.StatusCode);

        // Il ruolo è letto subito: la cache di appartenenza è stata invalidata.
        await InvitaAsync(anna, casa);
    }

    [Fact]
    public async Task Nome_vuoto_e_rifiutato()
    {
        var mario = await NuovoUtenteAsync("Mario");

        var risposta = await mario.PutAsync(Url(mario.AbitazioneId), new AbitazioneRichiesta("  "));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }
}
