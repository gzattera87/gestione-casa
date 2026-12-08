using System.Net;
using System.Net.Http.Json;
using Casa.Api.Movimenti;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.Movimenti;

// add-offline 1.3 — POST /movimenti idempotente rispetto a ChiaveClient
public sealed class IdempotenzaMovimentiTests(DatabaseFixture database) : MovimentiTestBase(database)
{
    private static MovimentoRichiesta Spesa(CasaDiProva casa, Guid chiave, decimal importo = 45.30m) =>
        new(TipoMovimento.Uscita, Gennaio10, importo, casa.Categoria("Spesa alimentare"), casa.Contanti, ChiaveClient: chiave);

    private Task<int> ContaAsync(int abitazioneId) =>
        ConDbAsync(db => db.Movimenti.IgnoreQueryFilters().CountAsync(m => m.AbitazioneId == abitazioneId));

    private static async Task<MovimentoDto> LeggiAsync(HttpResponseMessage risposta) =>
        (await risposta.Content.ReadFromJsonAsync<MovimentoDto>(ClientAnagrafiche.Json))!;

    [Fact]
    public async Task Primo_invio_risponde_201_con_l_id_numerico()
    {
        var casa = await NuovaCasaAsync();
        var chiave = Guid.NewGuid();

        var risposta = await casa.PostAsync(Spesa(casa, chiave));

        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        var creato = await LeggiAsync(risposta);
        Assert.True(creato.Id > 0);
        Assert.Equal($"{casa.Movimenti}/{creato.Id}", risposta.Headers.Location?.ToString());
        Assert.Equal(chiave, await ConDbAsync(db => db.Movimenti.IgnoreQueryFilters().Where(m => m.Id == creato.Id).Select(m => m.ChiaveClient).SingleAsync()));
    }

    [Fact]
    public async Task Invio_ripetuto_risponde_200_con_lo_stesso_movimento_senza_crearne_un_altro()
    {
        var casa = await NuovaCasaAsync();
        var chiave = Guid.NewGuid();
        var primo = await LeggiAsync(await casa.PostAsync(Spesa(casa, chiave)));

        // Il body non viene confrontato: la chiave identifica il tentativo.
        var risposta = await casa.PostAsync(Spesa(casa, chiave, importo: 99m));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var ripetuto = await LeggiAsync(risposta);
        Assert.Equal(primo.Id, ripetuto.Id);
        Assert.Equal(45.30m, ripetuto.Importo);
        Assert.Equal(1, await ContaAsync(casa.Client.AbitazioneId));
    }

    [Fact]
    public async Task Invii_concorrenti_con_la_stessa_chiave_creano_un_solo_movimento()
    {
        var casa = await NuovaCasaAsync();
        var chiave = Guid.NewGuid();

        var risposte = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => casa.PostAsync(Spesa(casa, chiave))));

        Assert.All(risposte, r => Assert.True(r.IsSuccessStatusCode, $"Stato {r.StatusCode}"));
        Assert.Single(risposte, r => r.StatusCode == HttpStatusCode.Created);
        var ids = await Task.WhenAll(risposte.Select(LeggiAsync));
        Assert.Single(ids.Select(m => m.Id).Distinct());
        Assert.Equal(1, await ContaAsync(casa.Client.AbitazioneId));
    }

    [Fact]
    public async Task Stessa_chiave_in_un_altra_abitazione_crea_un_nuovo_movimento()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        // Anna è membro anche di "Casa al mare" (di Mario).
        await ConDbAsync(async db =>
        {
            db.MembriAbitazione.Add(new MembroAbitazione
            {
                AbitazioneId = mare.Client.AbitazioneId,
                UtenteId = milano.Client.UtenteId,
                Ruolo = RuoloAbitazione.Membro,
            });
            return await db.SaveChangesAsync();
        });
        var chiave = Guid.NewGuid();
        var alMare = await LeggiAsync(await milano.Client.PostAsync(mare.Movimenti, Spesa(mare, chiave)));

        var risposta = await milano.PostAsync(Spesa(milano, chiave));

        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);
        var aMilano = await LeggiAsync(risposta);
        Assert.NotEqual(alMare.Id, aMilano.Id);
        Assert.Equal(1, await ContaAsync(milano.Client.AbitazioneId));
        Assert.Equal(1, await ContaAsync(mare.Client.AbitazioneId));
    }

    [Fact]
    public async Task Utente_non_membro_riceve_404_anche_con_una_chiave_gia_usata()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        var chiave = Guid.NewGuid();
        await mare.CreaAsync(Spesa(mare, chiave));

        var risposta = await milano.Client.PostAsync(mare.Movimenti, Spesa(mare, chiave));

        Assert.Equal(HttpStatusCode.NotFound, risposta.StatusCode);
        Assert.Equal(1, await ContaAsync(mare.Client.AbitazioneId));
    }

    [Fact]
    public async Task In_modifica_la_chiave_e_ignorata()
    {
        var casa = await NuovaCasaAsync();
        var chiave = Guid.NewGuid();
        var creato = await casa.CreaAsync(Spesa(casa, chiave));

        var modifica = await casa.Client.PutAsync($"{casa.Movimenti}/{creato.Id}", Spesa(casa, Guid.NewGuid(), importo: 50m));

        Assert.Equal(HttpStatusCode.OK, modifica.StatusCode);
        Assert.Equal(chiave, await ConDbAsync(db => db.Movimenti.IgnoreQueryFilters().Where(m => m.Id == creato.Id).Select(m => m.ChiaveClient).SingleAsync()));
    }
}
