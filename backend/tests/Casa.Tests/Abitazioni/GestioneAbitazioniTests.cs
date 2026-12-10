using System.Net;
using System.Net.Http.Json;
using Casa.Api.Abitazioni;
using Casa.Api.Anagrafiche;
using Casa.Api.Bollette;
using Casa.Domain;
using Casa.Infrastructure;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Bollette;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.Abitazioni;

// 4.5 — Eliminazione abitazione cancella tutti i dati collegati
// 4.6 — Nuova abitazione riceve i dati iniziali
public sealed class GestioneAbitazioniTests(DatabaseFixture database) : AbitazioniTestBase(database)
{
    [Fact]
    public async Task Nuova_abitazione_ha_l_utente_come_Amministratore_e_i_dati_iniziali()
    {
        var mario = await NuovoUtenteAsync("Mario");

        var risposta = await mario.PostAsync("/api/v1/abitazioni", new AbitazioneRichiesta("Casa al mare", " Via del Porto 3 "));

        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        var dto = (await risposta.Content.ReadFromJsonAsync<AbitazioneDto>(ClientAnagrafiche.Json))!;
        Assert.True(dto.Id > 0);
        Assert.Equal(new AbitazioneDto(dto.Id, "Casa al mare", "Via del Porto 3", RuoloAbitazione.Amministratore, 1), dto);
        Assert.Equal($"/api/v1/abitazioni/{dto.Id}", risposta.Headers.Location!.OriginalString);

        var me = await MeAsync(mario);
        Assert.Contains(me.Abitazioni, a => a.Id == dto.Id && a.Ruolo == "Amministratore");

        var categorie = await mario.Http.GetFromJsonAsync<List<CategoriaDto>>(Url(dto.Id, "categorie"), ClientAnagrafiche.Json);
        var modalita = await mario.Http.GetFromJsonAsync<List<ModalitaPagamentoDto>>(Url(dto.Id, "modalita-pagamento"), ClientAnagrafiche.Json);
        Assert.Equal(10, categorie!.Count);
        Assert.Equal(["Conto corrente", "Contanti"], modalita!.Select(m => m.Nome));
        // Dati propri, non condivisi con "Casa mia".
        var categorieCasaMia = await mario.CategorieAsync();
        Assert.Empty(categorie.Select(c => c.Id).Intersect(categorieCasaMia.Select(c => c.Id)));
    }

    [Fact]
    public async Task Creazione_senza_nome_e_rifiutata()
    {
        var mario = await NuovoUtenteAsync("Mario");

        var risposta = await mario.PostAsync("/api/v1/abitazioni", new AbitazioneRichiesta(""));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Eliminazione_cancella_membri_e_tutti_i_dati_dell_abitazione()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var anna = await NuovoUtenteAsync("Anna");
        var nuova = await mario.PostAsync("/api/v1/abitazioni", new AbitazioneRichiesta("Casa al mare"));
        var casaId = (await nuova.Content.ReadFromJsonAsync<AbitazioneDto>(ClientAnagrafiche.Json))!.Id;
        await EntraAsync(mario, casaId, anna);

        // Dati di ogni tipo, anche collegati fra loro: conto intestato con carta collegata, bolletta pagata, invito.
        var mare = await CaricaAsync(await ClientAnagrafiche.PerAbitazioneAsync(mario.Http, casaId));
        var conto = await mare.Client.CreaContoAsync("Conto Mario", mare.Client.UtenteId);
        var carta = await mare.Client.CreaModalitaAsync(new ModalitaPagamentoRichiesta("Carta", TipoModalita.Carta, ContoId: conto.Id));
        await mare.UscitaAsync(30m, Gennaio10, modalita: carta.Id);
        await mare.Client.CreaCategoriaAsync("Barca");
        var luce = await mare.LuceAsync();
        var bolletta = await mare.CreaBollettaAsync(BollettaLuce(luce.Id));
        Assert.Equal(HttpStatusCode.OK, (await mare.PagaAsync(bolletta.Id, Gennaio10, mare.Conto)).StatusCode);
        await InvitaAsync(mario, casaId);

        // Anna passa dal filtro: la sua appartenenza è in cache.
        Assert.Equal(HttpStatusCode.OK, (await anna.Http.GetAsync(Url(casaId, "prova"))).StatusCode);

        var risposta = await mario.Http.DeleteAsync(Url(casaId));

        Assert.Equal(HttpStatusCode.NoContent, risposta.StatusCode);
        Assert.Equal(0, await ConteggioDatiAsync(casaId));
        Assert.DoesNotContain((await MeAsync(mario)).Abitazioni, a => a.Id == casaId);
        Assert.DoesNotContain((await MeAsync(anna)).Abitazioni, a => a.Id == casaId);
        Assert.Equal(HttpStatusCode.NotFound, (await anna.Http.GetAsync(Url(casaId, "prova"))).StatusCode);

        // Le altre abitazioni sono intatte.
        Assert.Equal(10, (await mario.CategorieAsync()).Count);
    }

    private Task<int> ConteggioDatiAsync(int abitazioneId) => ConDbAsync(async db =>
        await db.Abitazioni.CountAsync(a => a.Id == abitazioneId)
        + await db.MembriAbitazione.CountAsync(m => m.AbitazioneId == abitazioneId)
        + await Di(db.Categorie, abitazioneId)
        + await Di(db.ModalitaPagamento, abitazioneId)
        + await Di(db.Conti, abitazioneId)
        + await Di(db.IntestatariConti, abitazioneId)
        + await Di(db.Movimenti, abitazioneId)
        + await Di(db.Utenze, abitazioneId)
        + await Di(db.Bollette, abitazioneId)
        + await Di(db.InvitiAbitazione, abitazioneId));

    private static Task<int> Di<T>(DbSet<T> set, int abitazioneId) where T : class, IDiAbitazione =>
        set.IgnoreQueryFilters().CountAsync(e => e.AbitazioneId == abitazioneId);

    private static BollettaRichiesta BollettaLuce(int utenzaId) =>
        new(utenzaId, new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 31), 118.60m, new DateOnly(2027, 1, 20), Consumo: 420m);
}
