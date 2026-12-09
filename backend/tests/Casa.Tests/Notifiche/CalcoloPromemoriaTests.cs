using Casa.Domain;
using Casa.Domain.Promemoria;

namespace Casa.Tests.Notifiche;

// promemoria-scadenze — Promemoria delle bollette, Un solo invio e raggruppamento (regole di calcolo).
public sealed class CalcoloPromemoriaTests
{
    private const int Milano = 1;
    private const int Genitori = 2;
    private const int Anna = 10;
    private const int Mario = 11;

    private static readonly DateOnly Scadenza = new(2027, 1, 20);

    private static BollettaDaRicordare Luce(decimal importo = 118.60m, DateOnly? pagata = null, int abitazioneId = Milano, int id = 100) =>
        new(id, abitazioneId, "Luce casa", importo, Scadenza, pagata);

    private static MembroDaAvvisare MembroAnna(int giorni = 3, bool attivi = true, int abitazioneId = Milano) =>
        new(Anna, abitazioneId, attivi, giorni);

    private static IReadOnlyList<PromemoriaDovuto> Dovuti(
        DateOnly oggi,
        BollettaDaRicordare[] bollette,
        MembroDaAvvisare[] membri,
        params PromemoriaRegistrato[] inviati) =>
        CalcoloPromemoria.Dovuti(oggi, bollette, membri, inviati);

    private static TipoPromemoria? TipoPerAnna(DateOnly oggi, BollettaDaRicordare bolletta, int giorni = 3, params PromemoriaRegistrato[] inviati) =>
        Dovuti(oggi, [bolletta], [MembroAnna(giorni)], inviati).SingleOrDefault()?.Tipo;

    [Fact]
    public void Preavviso_arriva_i_giorni_scelti_prima_della_scadenza()
    {
        Assert.Null(TipoPerAnna(new DateOnly(2027, 1, 16), Luce()));
        Assert.Equal(TipoPromemoria.Preavviso, TipoPerAnna(new DateOnly(2027, 1, 17), Luce()));
    }

    [Theory]
    [InlineData(1, 19)]
    [InlineData(3, 17)]
    [InlineData(7, 13)]
    public void Preavviso_personalizzato(int giorni, int primoGiorno)
    {
        Assert.Null(TipoPerAnna(new DateOnly(2027, 1, primoGiorno - 1), Luce(), giorni));
        Assert.Equal(TipoPromemoria.Preavviso, TipoPerAnna(new DateOnly(2027, 1, primoGiorno), Luce(), giorni));
    }

    [Fact]
    public void Preavviso_gia_inviato_non_si_ripete_nei_giorni_successivi()
    {
        var inviato = new PromemoriaRegistrato(100, Anna, TipoPromemoria.Preavviso);

        Assert.Null(TipoPerAnna(new DateOnly(2027, 1, 18), Luce(), 3, inviato));
        Assert.Null(TipoPerAnna(new DateOnly(2027, 1, 19), Luce(), 3, inviato));
    }

    [Fact]
    public void Scade_oggi()
    {
        var inviato = new PromemoriaRegistrato(100, Anna, TipoPromemoria.Preavviso);

        Assert.Equal(TipoPromemoria.Scadenza, TipoPerAnna(Scadenza, Luce(), 3, inviato));
    }

    [Fact]
    public void Scaduta_una_sola_volta_entro_7_giorni()
    {
        var giaScaduta = new PromemoriaRegistrato(100, Anna, TipoPromemoria.Scaduta);

        Assert.Equal(TipoPromemoria.Scaduta, TipoPerAnna(new DateOnly(2027, 1, 21), Luce()));
        Assert.Null(TipoPerAnna(new DateOnly(2027, 1, 22), Luce(), 3, giaScaduta));
        Assert.Equal(TipoPromemoria.Scaduta, TipoPerAnna(new DateOnly(2027, 1, 27), Luce()));
        Assert.Null(TipoPerAnna(new DateOnly(2027, 1, 28), Luce()));
    }

    [Fact]
    public void Bolletta_pagata_non_genera_promemoria()
    {
        var pagata = Luce(pagata: new DateOnly(2027, 1, 18));

        Assert.Null(TipoPerAnna(Scadenza, pagata));
        Assert.Null(TipoPerAnna(new DateOnly(2027, 1, 21), pagata));
    }

    [Fact]
    public void Bolletta_registrata_in_ritardo_riceve_solo_scade_oggi()
    {
        // Il 19/01 alle 9:00 non era ancora registrata: nessun preavviso inviato.
        var dovuti = Dovuti(Scadenza, [Luce()], [MembroAnna()]);

        Assert.Equal(TipoPromemoria.Scadenza, Assert.Single(dovuti).Tipo);
    }

    [Fact]
    public void Conguaglio_a_credito_non_genera_promemoria()
    {
        Assert.Null(TipoPerAnna(new DateOnly(2027, 1, 17), Luce(-25m)));
        Assert.Null(TipoPerAnna(Scadenza, Luce(-25m)));
    }

    [Fact]
    public void Giorno_saltato_recupera_il_preavviso_il_giorno_dopo()
    {
        // L'esecuzione del 17/01 non è avvenuta: nessun promemoria registrato.
        Assert.Equal(TipoPromemoria.Preavviso, TipoPerAnna(new DateOnly(2027, 1, 18), Luce()));
    }

    [Fact]
    public void Membro_con_promemoria_disattivati_non_riceve_nulla()
    {
        var dovuti = Dovuti(Scadenza, [Luce()], [MembroAnna(attivi: false)]);

        Assert.Empty(dovuti);
    }

    [Fact]
    public void Ogni_membro_riceve_solo_le_bollette_delle_sue_abitazioni_con_il_suo_preavviso()
    {
        var oggi = new DateOnly(2027, 1, 13);
        MembroDaAvvisare[] membri =
        [
            new(Mario, Milano, true, 7),
            MembroAnna(3),
            new(Mario, Genitori, false, 7),
        ];
        BollettaDaRicordare[] bollette = [Luce(), Luce(abitazioneId: Genitori, id: 200)];

        var dovuti = Dovuti(oggi, bollette, membri);

        var unico = Assert.Single(dovuti);
        Assert.Equal((Mario, 100, TipoPromemoria.Preavviso), (unico.Membro.UtenteId, unico.Bolletta.Id, unico.Tipo));
    }
}

// promemoria-scadenze — testi delle notifiche (D5).
public sealed class ComposizionePromemoriaTests
{
    private static readonly DateOnly Scadenza = new(2027, 1, 20);

    private static PromemoriaDovuto Promemoria(TipoPromemoria tipo, string nome = "Luce casa", decimal importo = 118.60m, DateOnly? scadenza = null, int id = 1) =>
        new(new BollettaDaRicordare(id, 7, nome, importo, scadenza ?? Scadenza, null), new MembroDaAvvisare(10, 7, true, 3), tipo);

    [Fact]
    public void Una_bolletta_in_preavviso()
    {
        var messaggio = ComposizionePromemoria.Componi("Casa Milano", new DateOnly(2027, 1, 17), [Promemoria(TipoPromemoria.Preavviso)]);

        Assert.Equal("Bolletta in scadenza · Casa Milano", messaggio.Titolo);
        Assert.Equal("Luce casa: 118,60 € entro mercoledì 20/01", messaggio.Testo);
        Assert.Equal("bollette", messaggio.Dati["tipo"]);
        Assert.Equal("7", messaggio.Dati["abitazioneId"]);
        Assert.Equal("/tabs/bollette?abitazione=7", messaggio.Dati["url"]);
    }

    [Fact]
    public void Scade_oggi()
    {
        var messaggio = ComposizionePromemoria.Componi("Casa Milano", Scadenza, [Promemoria(TipoPromemoria.Scadenza)]);

        Assert.Equal("Luce casa: 118,60 € scade oggi", messaggio.Testo);
    }

    [Fact]
    public void Scaduta_ieri()
    {
        var messaggio = ComposizionePromemoria.Componi("Casa Milano", new DateOnly(2027, 1, 21), [Promemoria(TipoPromemoria.Scaduta)]);

        Assert.Equal("Bolletta scaduta · Casa Milano", messaggio.Titolo);
        Assert.Equal("Luce casa: 118,60 € scaduta ieri", messaggio.Testo);
    }

    [Fact]
    public void Scaduta_da_piu_giorni_indica_la_data()
    {
        var messaggio = ComposizionePromemoria.Componi("Casa Milano", new DateOnly(2027, 1, 23), [Promemoria(TipoPromemoria.Scaduta)]);

        Assert.Equal("Luce casa: 118,60 € scaduta mercoledì 20/01", messaggio.Testo);
    }

    [Fact]
    public void Piu_bollette_in_una_notifica_con_la_piu_urgente_per_prima()
    {
        var oggi = new DateOnly(2027, 1, 17);
        var messaggio = ComposizionePromemoria.Componi("Casa Milano", oggi,
        [
            Promemoria(TipoPromemoria.Preavviso, "Gas", 64.2m, new DateOnly(2027, 1, 19), id: 2),
            Promemoria(TipoPromemoria.Preavviso, "Luce casa", id: 1),
            Promemoria(TipoPromemoria.Scadenza, "Acqua", 1234.5m, oggi, id: 3),
        ]);

        Assert.Equal("3 bollette da pagare · Casa Milano", messaggio.Titolo);
        Assert.Equal("Acqua: 1.234,50 € scade oggi e altre 2", messaggio.Testo);
    }

    [Fact]
    public void Due_bollette()
    {
        var messaggio = ComposizionePromemoria.Componi("Casa Milano", new DateOnly(2027, 1, 17),
        [
            Promemoria(TipoPromemoria.Preavviso, "Luce casa", id: 1),
            Promemoria(TipoPromemoria.Preavviso, "Gas", 64.2m, id: 2),
        ]);

        Assert.Equal("2 bollette da pagare · Casa Milano", messaggio.Titolo);
        Assert.Equal("Luce casa: 118,60 € entro mercoledì 20/01 e un'altra", messaggio.Testo);
    }
}
