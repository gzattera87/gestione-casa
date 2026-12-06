using System.Net.Http.Json;
using System.Text.Json;
using Casa.Domain;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests;

// 5.5 — /me restituisce più abitazioni con ruoli corretti
public sealed class MeTests(DatabaseFixture database) : ApiTestBase(database)
{
    public sealed record AbitazioneRisposta(int Id, string Nome, string Ruolo);

    public sealed record MeRisposta(int Id, string Email, string? NomeVisualizzato, List<AbitazioneRisposta> Abitazioni);

    [Fact]
    public async Task Restituisce_tutte_le_abitazioni_con_il_rispettivo_ruolo()
    {
        var uid = TokenDiProva.NuovoUid();
        var client = Factory.ClientPer(uid);
        var primo = await client.GetFromJsonAsync<MeRisposta>("/api/v1/me");

        var casaGenitori = await ConDbAsync(async db =>
        {
            var abitazione = new Abitazione { Nome = "Casa genitori" };
            db.MembriAbitazione.Add(new MembroAbitazione
            {
                Abitazione = abitazione,
                UtenteId = primo!.Id,
                Ruolo = RuoloAbitazione.Membro,
            });
            await db.SaveChangesAsync();
            return abitazione.Id;
        });

        var me = await client.GetFromJsonAsync<MeRisposta>("/api/v1/me");

        Assert.Equal(2, me!.Abitazioni.Count);
        Assert.Contains(me.Abitazioni, a => a.Nome == "Casa mia" && a.Ruolo == "Amministratore");
        Assert.Contains(me.Abitazioni, a => a.Id == casaGenitori && a.Ruolo == "Membro");
        Assert.Equal("mario@example.com", me.Email);
        Assert.Equal("Mario Rossi", me.NomeVisualizzato);
    }

    [Fact]
    public async Task Non_espone_il_Firebase_UID()
    {
        var uid = TokenDiProva.NuovoUid();

        var json = await Factory.ClientPer(uid).GetStringAsync("/api/v1/me");

        Assert.DoesNotContain(uid, json);
        using var documento = JsonDocument.Parse(json);
        Assert.False(documento.RootElement.TryGetProperty("firebaseUid", out _));
    }
}
