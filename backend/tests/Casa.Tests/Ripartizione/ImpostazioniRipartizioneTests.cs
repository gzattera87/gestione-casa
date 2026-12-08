using System.Net;
using Casa.Api.Ripartizione;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.Ripartizione;

// 3.1 — Impostazioni della ripartizione e pesi dei membri
public sealed class ImpostazioniRipartizioneTests(DatabaseFixture database) : RipartizioneTestBase(database)
{
    [Fact]
    public async Task Di_default_la_ripartizione_e_disattivata_con_pesi_a_uno()
    {
        var (mario, anna) = await MarioEAnnaAsync();

        var impostazioni = await ImpostazioniAsync(anna, mario.AbitazioneId);

        Assert.False(impostazioni.Attiva);
        Assert.Null(impostazioni.Dal);
        Assert.Equal([1, 1], impostazioni.Quote.Select(q => q.Peso));
    }

    [Fact]
    public async Task Attivazione_50_50()
    {
        var (mario, anna) = await MarioEAnnaAsync();

        var impostazioni = await AttivaAsync(mario, mario.AbitazioneId);

        Assert.True(impostazioni.Attiva);
        Assert.Equal(Gennaio1, impostazioni.Dal);
        Assert.Equal(["Mario", "Anna"], impostazioni.Quote.Select(q => q.Nome));
        Assert.Equal([1, 1], impostazioni.Quote.Select(q => q.Peso));
        Assert.Equal([50m, 50m], impostazioni.Quote.Select(q => q.Percentuale));

        // Anche un Membro consulta le impostazioni.
        Assert.Equal(impostazioni.Quote, (await ImpostazioniAsync(anna, mario.AbitazioneId)).Quote);
    }

    [Fact]
    public async Task Quote_60_40()
    {
        var (mario, anna) = await MarioEAnnaAsync();

        var impostazioni = await AttivaAsync(mario, mario.AbitazioneId,
            new PesoRichiesta(mario.UtenteId, 3), new PesoRichiesta(anna.UtenteId, 2));

        Assert.Equal([3, 2], impostazioni.Quote.Select(q => q.Peso));
        Assert.Equal([60m, 40m], impostazioni.Quote.Select(q => q.Percentuale));
    }

    [Fact]
    public async Task Modifica_da_parte_di_un_Membro()
    {
        var (mario, anna) = await MarioEAnnaAsync();

        var risposta = await ImpostaAsync(anna, mario.AbitazioneId, true, Gennaio1, new PesoRichiesta(anna.UtenteId, 1));

        Assert.Equal(HttpStatusCode.Forbidden, risposta.StatusCode);
        Assert.False((await ImpostazioniAsync(mario, mario.AbitazioneId)).Attiva);
    }

    [Fact]
    public async Task Tutti_i_pesi_a_zero()
    {
        var (mario, anna) = await MarioEAnnaAsync();

        var risposta = await ImpostaAsync(mario, mario.AbitazioneId, true, Gennaio1,
            new PesoRichiesta(mario.UtenteId, 0), new PesoRichiesta(anna.UtenteId, 0));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        Assert.False((await ImpostazioniAsync(mario, mario.AbitazioneId)).Attiva);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public async Task Peso_fuori_intervallo_e_rifiutato(int peso)
    {
        var mario = await NuovoUtenteAsync("Mario");

        var risposta = await ImpostaAsync(mario, mario.AbitazioneId, true, Gennaio1, new PesoRichiesta(mario.UtenteId, peso));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Attivazione_senza_data_e_rifiutata()
    {
        var mario = await NuovoUtenteAsync("Mario");

        var risposta = await ImpostaAsync(mario, mario.AbitazioneId, true, null);

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Peso_per_chi_non_e_membro_e_rifiutato()
    {
        var mario = await NuovoUtenteAsync("Mario");
        var estraneo = await NuovoUtenteAsync("Luca");

        var risposta = await ImpostaAsync(mario, mario.AbitazioneId, true, Gennaio1, new PesoRichiesta(estraneo.UtenteId, 1));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Nuovo_membro_riceve_peso_uno_e_chi_esce_perde_il_peso()
    {
        var (mario, anna) = await MarioEAnnaAsync();
        var casa = mario.AbitazioneId;
        await AttivaAsync(mario, casa, new PesoRichiesta(mario.UtenteId, 3), new PesoRichiesta(anna.UtenteId, 2));

        var luca = await NuovoUtenteAsync("Luca");
        await EntraAsync(mario, casa, luca);
        var conLuca = await ImpostazioniAsync(mario, casa);
        Assert.Equal([3, 2, 1], conLuca.Quote.Select(q => q.Peso));
        Assert.Equal(3, await ContaPesiAsync(casa));

        var rimozione = await mario.Http.DeleteAsync(Url(casa, $"membri/{await MembroIdAsync(mario, casa, anna)}"));
        Assert.Equal(HttpStatusCode.NoContent, rimozione.StatusCode);

        var senzaAnna = await ImpostazioniAsync(mario, casa);
        Assert.Equal(["Mario", "Luca"], senzaAnna.Quote.Select(q => q.Nome));
        Assert.Equal([75m, 25m], senzaAnna.Quote.Select(q => q.Percentuale));
        Assert.Equal(2, await ContaPesiAsync(casa));
    }

    [Fact]
    public async Task Disattivare_conserva_i_pesi()
    {
        var (mario, anna) = await MarioEAnnaAsync();
        await AttivaAsync(mario, mario.AbitazioneId, new PesoRichiesta(mario.UtenteId, 3), new PesoRichiesta(anna.UtenteId, 2));

        var risposta = await ImpostaAsync(mario, mario.AbitazioneId, false, Gennaio1);
        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);

        var impostazioni = await ImpostazioniAsync(mario, mario.AbitazioneId);
        Assert.False(impostazioni.Attiva);
        Assert.Equal([3, 2], impostazioni.Quote.Select(q => q.Peso));
    }

    private Task<int> ContaPesiAsync(int abitazioneId) =>
        ConDbAsync(db => db.QuoteMembri.IgnoreQueryFilters().CountAsync(q => q.AbitazioneId == abitazioneId));
}
