using System.Net;
using System.Net.Http.Json;
using Casa.Api.Notifiche;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;

namespace Casa.Tests.Notifiche;

// promemoria-scadenze — Preferenze per abitazione, Isolamento dei promemoria tra abitazioni.
public sealed class PreferenzeNotificheTests(DatabaseFixture database) : ApiTestBase(database)
{
    private static string Url(int abitazioneId) => $"/api/v1/abitazioni/{abitazioneId}/notifiche/preferenze";

    private static async Task<PreferenzeNotificheDto> LeggiAsync(ClientAnagrafiche client) =>
        (await client.Http.GetFromJsonAsync<PreferenzeNotificheDto>(Url(client.AbitazioneId), ClientAnagrafiche.Json))!;

    /// <summary>Aggiunge l'utente di <paramref name="client"/> come Membro dell'abitazione indicata.</summary>
    private Task AggiungiMembroAsync(ClientAnagrafiche client, int abitazioneId) =>
        ConDbAsync(async db =>
        {
            db.MembriAbitazione.Add(new MembroAbitazione { AbitazioneId = abitazioneId, UtenteId = client.UtenteId, Ruolo = RuoloAbitazione.Membro });
            return await db.SaveChangesAsync();
        });

    [Fact]
    public async Task Valori_iniziali_sono_attivi_con_3_giorni()
    {
        var client = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));

        var preferenze = await LeggiAsync(client);

        Assert.Equal(new PreferenzeNotificheDto(true, 3), preferenze);
    }

    [Fact]
    public async Task Preavviso_personalizzato_vale_solo_per_il_membro()
    {
        var mario = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));
        var annaHttp = Factory.ClientPer(TokenDiProva.NuovoUid(), "Anna Bianchi");
        var annaPropria = await ClientAnagrafiche.CreaAsync(annaHttp);
        await AggiungiMembroAsync(annaPropria, mario.AbitazioneId);
        var anna = await ClientAnagrafiche.PerAbitazioneAsync(annaHttp, mario.AbitazioneId);

        var risposta = await mario.PutAsync(Url(mario.AbitazioneId), new PreferenzeNotificheDto(true, 7));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.Equal(new PreferenzeNotificheDto(true, 7), await LeggiAsync(mario));
        Assert.Equal(new PreferenzeNotificheDto(true, 3), await LeggiAsync(anna));
    }

    [Fact]
    public async Task Promemoria_disattivati_per_un_abitazione_restano_attivi_nelle_altre()
    {
        var marioHttp = Factory.ClientPer(TokenDiProva.NuovoUid());
        var milano = await ClientAnagrafiche.CreaAsync(marioHttp);
        var genitoriProprietario = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid(), "Luisa Rossi"));
        await AggiungiMembroAsync(milano, genitoriProprietario.AbitazioneId);
        var genitori = await ClientAnagrafiche.PerAbitazioneAsync(marioHttp, genitoriProprietario.AbitazioneId);

        (await genitori.PutAsync(Url(genitori.AbitazioneId), new PreferenzeNotificheDto(false, 3))).EnsureSuccessStatusCode();

        Assert.False((await LeggiAsync(genitori)).PromemoriaBollette);
        Assert.True((await LeggiAsync(milano)).PromemoriaBollette);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Preavviso_non_valido_risponde_400(int giorni)
    {
        var client = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));

        var risposta = await client.PutAsync(Url(client.AbitazioneId), new PreferenzeNotificheDto(true, giorni));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        Assert.Equal(new PreferenzeNotificheDto(true, 3), await LeggiAsync(client));
    }

    [Fact]
    public async Task Preferenze_di_un_abitazione_non_propria_rispondono_404()
    {
        var mario = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid()));
        var estraneo = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid(), "Carlo Verdi"));

        var put = await estraneo.PutAsync(Url(mario.AbitazioneId), new PreferenzeNotificheDto(false, 1));
        var get = await estraneo.Http.GetAsync(Url(mario.AbitazioneId));

        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(new PreferenzeNotificheDto(true, 3), await LeggiAsync(mario));
    }
}
