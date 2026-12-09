using Casa.Domain;
using Casa.Infrastructure;
using Casa.Tests.Bollette;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Casa.Tests.Notifiche;

/// <summary>Vincoli di PromemoriaInviato, DispositivoNotifiche e delle preferenze su MembroAbitazione.</summary>
public sealed class PromemoriaDbTests(DatabaseFixture database) : BolletteTestBase(database)
{
    private async Task<(CasaDiProva Casa, int BollettaId)> CasaConBollettaAsync()
    {
        var casa = await NuovaCasaAsync();
        var luce = await casa.LuceAsync();
        var bolletta = await casa.CreaBollettaAsync(BollettaLuce(luce.Id));
        return (casa, bolletta.Id);
    }

    private Task<int> InserisciPromemoriaAsync(int abitazioneId, int bollettaId, int utenteId, short tipo = 1) =>
        ConDbAsync(db => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "PromemoriaInviato" ("AbitazioneId", "BollettaId", "UtenteId", "Tipo", "InviatoIl", "CreatoIl", "ModificatoIl")
            VALUES ({abitazioneId}, {bollettaId}, {utenteId}, {tipo}, now(), now(), now())
            """));

    private Task<int> ContaPromemoriaAsync(int bollettaId) =>
        ConDbAsync(db => db.PromemoriaInviati.CountAsync(p => p.BollettaId == bollettaId));

    [Fact]
    public async Task Eliminare_una_bolletta_elimina_i_suoi_promemoria()
    {
        var (casa, bollettaId) = await CasaConBollettaAsync();
        await InserisciPromemoriaAsync(casa.Client.AbitazioneId, bollettaId, casa.Client.UtenteId);
        Assert.Equal(1, await ContaPromemoriaAsync(bollettaId));

        var risposta = await casa.Client.Http.DeleteAsync($"{casa.Bollette()}/{bollettaId}");

        risposta.EnsureSuccessStatusCode();
        Assert.Equal(0, await ContaPromemoriaAsync(bollettaId));
    }

    [Fact]
    public async Task Lo_stesso_promemoria_non_puo_essere_registrato_due_volte()
    {
        var (casa, bollettaId) = await CasaConBollettaAsync();
        await InserisciPromemoriaAsync(casa.Client.AbitazioneId, bollettaId, casa.Client.UtenteId);

        var errore = await Assert.ThrowsAsync<PostgresException>(
            () => InserisciPromemoriaAsync(casa.Client.AbitazioneId, bollettaId, casa.Client.UtenteId));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, errore.SqlState);
        Assert.Equal("IX_PromemoriaInviato_BollettaId_UtenteId_Tipo", errore.ConstraintName);
    }

    [Fact]
    public async Task Promemoria_con_bolletta_di_un_altra_abitazione_e_rifiutato()
    {
        var (_, bollettaId) = await CasaConBollettaAsync();
        var altra = await NuovaCasaAsync("Anna Bianchi");

        var errore = await Assert.ThrowsAsync<PostgresException>(
            () => InserisciPromemoriaAsync(altra.Client.AbitazioneId, bollettaId, altra.Client.UtenteId));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, errore.SqlState);
    }

    [Fact]
    public async Task Preavviso_fuori_da_1_3_7_e_rifiutato_dal_check()
    {
        var casa = await NuovaCasaAsync();

        var errore = await Assert.ThrowsAsync<PostgresException>(() => ConDbAsync(db => db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "MembroAbitazione" SET "GiorniPreavvisoBollette" = 5
            WHERE "AbitazioneId" = {casa.Client.AbitazioneId} AND "UtenteId" = {casa.Client.UtenteId}
            """)));

        Assert.Equal(PostgresErrorCodes.CheckViolation, errore.SqlState);
        Assert.Equal("CK_MembroAbitazione_GiorniPreavvisoBollette", errore.ConstraintName);
    }

    [Fact]
    public async Task Nuovo_membro_ha_promemoria_attivi_con_3_giorni_e_false_viene_salvato()
    {
        var casa = await NuovaCasaAsync();

        var preferenze = await ConDbAsync(db => db.MembriAbitazione
            .Where(m => m.AbitazioneId == casa.Client.AbitazioneId)
            .Select(m => new { m.PromemoriaBollette, m.GiorniPreavvisoBollette })
            .SingleAsync());
        Assert.True(preferenze.PromemoriaBollette);
        Assert.Equal(3, preferenze.GiorniPreavvisoBollette);

        // Un membro inserito già con promemoria disattivati non prende il default del database.
        var membroId = await ConDbAsync(async db =>
        {
            var abitazione = new Abitazione { Nome = "Casa genitori" };
            var membro = new MembroAbitazione
            {
                Abitazione = abitazione,
                UtenteId = casa.Client.UtenteId,
                Ruolo = RuoloAbitazione.Membro,
                PromemoriaBollette = false,
            };
            db.MembriAbitazione.Add(membro);
            await db.SaveChangesAsync();
            return membro.Id;
        });
        Assert.False(await ConDbAsync(db => db.MembriAbitazione.Where(m => m.Id == membroId).Select(m => m.PromemoriaBollette).SingleAsync()));
    }

    [Fact]
    public async Task Token_duplicato_e_rifiutato()
    {
        var casa = await NuovaCasaAsync();
        var token = "token-" + Guid.NewGuid().ToString("N");
        await ConDbAsync(async db =>
        {
            db.DispositiviNotifiche.Add(new DispositivoNotifiche { UtenteId = casa.Client.UtenteId, Token = token, Piattaforma = PiattaformaPush.Web });
            return await db.SaveChangesAsync();
        });

        var errore = await Assert.ThrowsAsync<DbUpdateException>(() => ConDbAsync(async db =>
        {
            db.DispositiviNotifiche.Add(new DispositivoNotifiche { UtenteId = casa.Client.UtenteId, Token = token, Piattaforma = PiattaformaPush.Web });
            return await db.SaveChangesAsync();
        }));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, (errore.InnerException as PostgresException)?.SqlState);
    }
}
