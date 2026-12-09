using System.Net.Http.Json;
using Casa.Api.Bollette;
using Casa.Api.Notifiche;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Bollette;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Casa.Tests.Notifiche;

/// <summary>API con orologio finto e notificatore finto: <see cref="Oggi"/> imposta le 9:00 ora italiana.</summary>
public abstract class PromemoriaTestBase : MovimentiTestBase
{
    protected static readonly DateOnly Gennaio17 = new(2027, 1, 17);
    protected static readonly DateOnly Gennaio20 = new(2027, 1, 20);

    private readonly FakeTimeProvider _tempo;

    protected PromemoriaTestBase(DatabaseFixture database) : this(database, new FakeTimeProvider()) { }

    private PromemoriaTestBase(DatabaseFixture database, FakeTimeProvider tempo)
        : base(database, s => s.AddSingleton<TimeProvider>(tempo))
    {
        _tempo = tempo;
        Oggi(new DateOnly(2027, 1, 1));
    }

    /// <summary>Le 9:00 di gennaio in Italia sono le 8:00 UTC.</summary>
    protected void Oggi(DateOnly data) =>
        _tempo.SetUtcNow(new DateTimeOffset(data.ToDateTime(new TimeOnly(8, 0)), TimeSpan.Zero));

    protected static string NuovoToken() => "fcm-" + Guid.NewGuid().ToString("N");

    protected static async Task<string> RegistraDispositivoAsync(HttpClient client, string? token = null)
    {
        token ??= NuovoToken();
        var risposta = await client.PostAsJsonAsync(
            "/api/v1/me/dispositivi", new DispositivoRichiesta(token, PiattaformaPush.Web), ClientAnagrafiche.Json);
        risposta.EnsureSuccessStatusCode();
        return token;
    }

    protected async Task<RiepilogoPromemoria> EseguiAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<EsecuzionePromemoria>().EseguiAsync(CancellationToken.None);
    }

    /// <summary>Le notifiche arrivate a un token.</summary>
    protected List<NotificatoreFinto.Invio> Ricevute(string token) =>
        Factory.Notifiche.Inviati.Where(i => i.Token == token).ToList();

    protected static async Task<BollettaDto> BollettaAsync(CasaDiProva casa, string utenza, decimal importo, DateOnly scadenza)
    {
        var u = await casa.LuceAsync(utenza);
        return await casa.CreaBollettaAsync(new BollettaRichiesta(
            u.Id, new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 31), importo, scadenza));
    }
}

// promemoria-scadenze — Un solo invio e raggruppamento, Isolamento dei promemoria tra abitazioni.
public sealed class EsecuzionePromemoriaTests(DatabaseFixture database) : PromemoriaTestBase(database)
{
    [Fact]
    public async Task Preavviso_arriva_una_volta_anche_se_l_esecuzione_e_ripetuta()
    {
        var anna = await NuovaCasaAsync("Anna Bianchi");
        var token = await RegistraDispositivoAsync(anna.Client.Http);
        await BollettaAsync(anna, "Luce casa", 118.60m, Gennaio20);
        Oggi(Gennaio17);

        var primo = await EseguiAsync();
        await EseguiAsync();

        var ricevuta = Assert.Single(Ricevute(token));
        Assert.Equal("Bolletta in scadenza · Casa mia", ricevuta.Messaggio.Titolo);
        Assert.Equal("Luce casa: 118,60 € entro mercoledì 20/01", ricevuta.Messaggio.Testo);
        Assert.Equal($"/tabs/bollette?abitazione={anna.Client.AbitazioneId}", ricevuta.Messaggio.Dati["url"]);
        Assert.True(primo.Notifiche >= 1);
    }

    [Fact]
    public async Task Preavviso_scadenza_e_scaduta_arrivano_nei_rispettivi_giorni()
    {
        var anna = await NuovaCasaAsync("Anna Bianchi");
        var token = await RegistraDispositivoAsync(anna.Client.Http);
        await BollettaAsync(anna, "Luce casa", 118.60m, Gennaio20);

        foreach (var giorno in Enumerable.Range(16, 10))
        {
            Oggi(new DateOnly(2027, 1, giorno));
            await EseguiAsync();
        }

        Assert.Equal(
            ["Luce casa: 118,60 € entro mercoledì 20/01", "Luce casa: 118,60 € scade oggi", "Luce casa: 118,60 € scaduta ieri"],
            Ricevute(token).Select(r => r.Messaggio.Testo));
    }

    [Fact]
    public async Task Piu_bollette_della_stessa_abitazione_in_una_sola_notifica()
    {
        var anna = await NuovaCasaAsync("Anna Bianchi");
        var token = await RegistraDispositivoAsync(anna.Client.Http);
        await BollettaAsync(anna, "Luce casa", 118.60m, Gennaio20);
        await BollettaAsync(anna, "Gas", 64.20m, Gennaio20);
        Oggi(Gennaio17);

        await EseguiAsync();

        var ricevuta = Assert.Single(Ricevute(token));
        Assert.Equal("2 bollette da pagare · Casa mia", ricevuta.Messaggio.Titolo);
        var registrati = await ConDbAsync(db => db.PromemoriaInviati.CountAsync(p => p.AbitazioneId == anna.Client.AbitazioneId));
        Assert.Equal(2, registrati);
    }

    [Fact]
    public async Task Notifica_arriva_a_tutti_i_dispositivi_del_membro()
    {
        var anna = await NuovaCasaAsync("Anna Bianchi");
        var telefono = await RegistraDispositivoAsync(anna.Client.Http);
        var computer = await RegistraDispositivoAsync(anna.Client.Http);
        await BollettaAsync(anna, "Luce casa", 118.60m, Gennaio20);
        Oggi(Gennaio17);

        await EseguiAsync();

        Assert.Single(Ricevute(telefono));
        Assert.Single(Ricevute(computer));
    }

    [Fact]
    public async Task Dispositivo_non_piu_valido_viene_rimosso_e_gli_altri_ricevono()
    {
        var anna = await NuovaCasaAsync("Anna Bianchi");
        var valido = await RegistraDispositivoAsync(anna.Client.Http);
        var scaduto = await RegistraDispositivoAsync(anna.Client.Http);
        Factory.Notifiche.TokenNonValidi[scaduto] = true;
        await BollettaAsync(anna, "Luce casa", 118.60m, Gennaio20);
        Oggi(Gennaio17);

        var riepilogo = await EseguiAsync();

        Assert.Single(Ricevute(valido));
        Assert.True(riepilogo.TokenRimossi >= 1);
        var rimasti = await ConDbAsync(db => db.DispositiviNotifiche.Where(d => d.UtenteId == anna.Client.UtenteId).Select(d => d.Token).ToListAsync());
        Assert.Equal([valido], rimasti);
    }

    [Fact]
    public async Task Senza_dispositivi_che_ricevono_il_promemoria_non_e_registrato()
    {
        var anna = await NuovaCasaAsync("Anna Bianchi");
        var scaduto = await RegistraDispositivoAsync(anna.Client.Http);
        Factory.Notifiche.TokenNonValidi[scaduto] = true;
        await BollettaAsync(anna, "Luce casa", 118.60m, Gennaio20);
        Oggi(Gennaio17);

        await EseguiAsync();

        Assert.Equal(0, await ConDbAsync(db => db.PromemoriaInviati.CountAsync(p => p.UtenteId == anna.Client.UtenteId)));
    }

    [Fact]
    public async Task Membro_rimosso_non_riceve_i_promemoria_dell_abitazione()
    {
        var mario = await NuovaCasaAsync();
        var marioToken = await RegistraDispositivoAsync(mario.Client.Http);
        var annaHttp = Factory.ClientPer(TokenDiProva.NuovoUid(), "Anna Bianchi");
        var annaToken = await RegistraDispositivoAsync(annaHttp);
        var annaId = (await ClientAnagrafiche.CreaAsync(annaHttp)).UtenteId;
        await ConDbAsync(async db =>
        {
            db.MembriAbitazione.Add(new MembroAbitazione { AbitazioneId = mario.Client.AbitazioneId, UtenteId = annaId, Ruolo = RuoloAbitazione.Membro });
            return await db.SaveChangesAsync();
        });
        await BollettaAsync(mario, "Luce casa", 118.60m, Gennaio20);

        // Rimossa il 16/01: il 17/01 non riceve nulla, Mario sì.
        Oggi(new DateOnly(2027, 1, 16));
        await ConDbAsync(db => db.MembriAbitazione
            .Where(m => m.AbitazioneId == mario.Client.AbitazioneId && m.UtenteId == annaId)
            .ExecuteDeleteAsync());
        Oggi(Gennaio17);
        await EseguiAsync();

        Assert.Empty(Ricevute(annaToken));
        Assert.Single(Ricevute(marioToken));
    }

    [Fact]
    public async Task Promemoria_disattivati_non_arrivano()
    {
        var anna = await NuovaCasaAsync("Anna Bianchi");
        var token = await RegistraDispositivoAsync(anna.Client.Http);
        (await anna.Client.PutAsync(
            $"/api/v1/abitazioni/{anna.Client.AbitazioneId}/notifiche/preferenze",
            new PreferenzeNotificheDto(false, 3))).EnsureSuccessStatusCode();
        await BollettaAsync(anna, "Luce casa", 118.60m, Gennaio20);
        Oggi(Gennaio20);

        await EseguiAsync();

        Assert.Empty(Ricevute(token));
    }

    [Fact]
    public async Task Bolletta_pagata_non_genera_promemoria()
    {
        var mario = await NuovaCasaAsync();
        var token = await RegistraDispositivoAsync(mario.Client.Http);
        var bolletta = await BollettaAsync(mario, "Luce casa", 118.60m, Gennaio20);
        Oggi(new DateOnly(2027, 1, 18));
        (await mario.PagaAsync(bolletta.Id, new DateOnly(2027, 1, 18), mario.Conto)).EnsureSuccessStatusCode();

        Oggi(Gennaio20);
        await EseguiAsync();
        Oggi(new DateOnly(2027, 1, 21));
        await EseguiAsync();

        Assert.Empty(Ricevute(token));
    }

    [Fact]
    public async Task Dispositivi_non_rinnovati_da_270_giorni_vengono_eliminati()
    {
        var anna = await NuovaCasaAsync("Anna Bianchi");
        var vecchio = await RegistraDispositivoAsync(anna.Client.Http);
        Oggi(new DateOnly(2027, 1, 1).AddDays(DispositivoNotifiche.GiorniInattivitaMassima));
        var recente = await RegistraDispositivoAsync(anna.Client.Http);
        Oggi(new DateOnly(2027, 1, 2).AddDays(DispositivoNotifiche.GiorniInattivitaMassima));

        await EseguiAsync();

        var rimasti = await ConDbAsync(db => db.DispositiviNotifiche.Where(d => d.UtenteId == anna.Client.UtenteId).Select(d => d.Token).ToListAsync());
        Assert.Equal([recente], rimasti);
        Assert.DoesNotContain(vecchio, rimasti);
    }
}
