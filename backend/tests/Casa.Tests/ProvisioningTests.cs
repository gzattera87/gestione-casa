using System.Net;
using Casa.Domain;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests;

// 5.2 — Provisioning crea utente, abitazione e membro una sola volta
public sealed class ProvisioningTests(DatabaseFixture database) : ApiTestBase(database)
{
    [Fact]
    public async Task Primo_accesso_crea_utente_e_Casa_mia_con_Amministratore()
    {
        var uid = TokenDiProva.NuovoUid();

        var risposta = await Factory.ClientPer(uid).GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        var membri = await ConDbAsync(db => db.MembriAbitazione
            .Include(m => m.Abitazione)
            .Where(m => m.Utente.FirebaseUid == uid)
            .ToListAsync());
        var membro = Assert.Single(membri);
        Assert.Equal(RuoloAbitazione.Amministratore, membro.Ruolo);
        Assert.Equal("Casa mia", membro.Abitazione.Nome);

        var membriAbitazione = await ConDbAsync(db => db.MembriAbitazione.CountAsync(m => m.AbitazioneId == membro.AbitazioneId));
        Assert.Equal(1, membriAbitazione);
    }

    [Fact]
    public async Task Accessi_successivi_non_creano_altri_record()
    {
        var uid = TokenDiProva.NuovoUid();
        var client = Factory.ClientPer(uid);

        await client.GetAsync("/api/v1/me");
        await client.GetAsync("/api/v1/me");
        // Nuova istanza dell'API: la cache in memoria è vuota, si passa dal database.
        await using var altraIstanza = new CasaApiFactory(Database);
        await altraIstanza.ClientPer(uid).GetAsync("/api/v1/me");

        Assert.Equal(1, await ConDbAsync(db => db.Utenti.CountAsync(u => u.FirebaseUid == uid)));
        Assert.Equal(1, await ConDbAsync(db => db.MembriAbitazione.CountAsync(m => m.Utente.FirebaseUid == uid)));
    }

    [Fact]
    public async Task Richieste_concorrenti_al_primo_accesso_creano_un_solo_utente()
    {
        var uid = TokenDiProva.NuovoUid();
        var client = Factory.ClientPer(uid);

        var risposte = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => client.GetAsync("/api/v1/me")));

        Assert.All(risposte, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(1, await ConDbAsync(db => db.Utenti.CountAsync(u => u.FirebaseUid == uid)));
    }

    [Fact]
    public async Task Accesso_successivo_aggiorna_il_nome_visualizzato()
    {
        var uid = TokenDiProva.NuovoUid();
        await Factory.ClientPer(uid, nome: "Mario").GetAsync("/api/v1/me");

        await Factory.ClientPer(uid, nome: "Mario Rossi").GetAsync("/api/v1/me");

        var nome = await ConDbAsync(db => db.Utenti.Where(u => u.FirebaseUid == uid).Select(u => u.NomeVisualizzato).SingleAsync());
        Assert.Equal("Mario Rossi", nome);
    }

    private DatabaseFixture Database { get; } = database;
}
