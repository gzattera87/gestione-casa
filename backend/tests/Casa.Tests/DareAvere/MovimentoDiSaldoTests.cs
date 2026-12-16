using Casa.Domain;

namespace Casa.Tests.DareAvere;

// dare-avere — Saldo di una o più voci: verso, importo e descrizione del movimento generato.
public sealed class MovimentoDiSaldoTests
{
    private static readonly DateOnly Febbraio10 = new(2027, 2, 10);

    private static VoceDareAvere Voce(
        TipoVoceDareAvere tipo, string controparte, string? descrizione = null, decimal importo = 50m, int giorno = 1) => new()
    {
        AbitazioneId = 7,
        CreatoDaUtenteId = 3,
        Tipo = tipo,
        Controparte = controparte,
        Importo = importo,
        Data = new DateOnly(2027, 2, giorno),
        Descrizione = descrizione,
    };

    private static Movimento Salda(params VoceDareAvere[] voci) =>
        VoceDareAvere.CreaMovimento(voci, Febbraio10, 4, 9);

    [Fact]
    public void Un_debito_genera_un_uscita_del_proprietario()
    {
        var movimento = Salda(Voce(TipoVoceDareAvere.Debito, "Paolo"));

        Assert.Equal(TipoMovimento.Uscita, movimento.Tipo);
        Assert.Equal(50m, movimento.Importo);
        Assert.Equal(Febbraio10, movimento.Data);
        Assert.Equal(4, movimento.ModalitaPagamentoId);
        Assert.Equal(9, movimento.CategoriaId);
        Assert.Equal(7, movimento.AbitazioneId);
        Assert.Equal(3, movimento.CreatoDaUtenteId);
        Assert.Null(movimento.FornitoreId);
        Assert.Equal("Debito verso Paolo", movimento.Descrizione);
    }

    [Fact]
    public void Un_credito_genera_un_entrata_con_la_descrizione_della_voce()
    {
        var movimento = Salda(Voce(TipoVoceDareAvere.Credito, "Luca", "Cena pizzeria"));

        Assert.Equal(TipoMovimento.Entrata, movimento.Tipo);
        Assert.Equal("Credito da Luca – Cena pizzeria", movimento.Descrizione);
    }

    [Fact]
    public void La_descrizione_e_troncata_alla_lunghezza_del_movimento()
    {
        var voce = Voce(TipoVoceDareAvere.Credito, new string('a', 80), new string('b', 200));

        var movimento = Salda(voce);

        Assert.Equal(Movimento.LunghezzaDescrizione, movimento.Descrizione!.Length);
        Assert.StartsWith("Credito da aaa", movimento.Descrizione);
    }

    [Fact]
    public void Piu_voci_sommano_gli_importi_e_uniscono_le_descrizioni_in_ordine_di_data()
    {
        var movimento = Salda(
            Voce(TipoVoceDareAvere.Debito, "paolo", "Regalo", 12.50m, giorno: 3),
            Voce(TipoVoceDareAvere.Debito, "Paolo", "Cena", 50m, giorno: 1),
            Voce(TipoVoceDareAvere.Debito, "PAOLO", null, 20m, giorno: 2));

        Assert.Equal(82.50m, movimento.Importo);
        Assert.Equal("Debito verso Paolo – Cena, Regalo", movimento.Descrizione);
    }

    [Fact]
    public void Piu_voci_senza_descrizione_hanno_solo_la_controparte()
    {
        var movimento = Salda(
            Voce(TipoVoceDareAvere.Debito, "Paolo"), Voce(TipoVoceDareAvere.Debito, "Paolo", "  ", giorno: 2));

        Assert.Equal("Debito verso Paolo", movimento.Descrizione);
    }

    [Fact]
    public void La_descrizione_di_piu_voci_e_troncata()
    {
        var movimento = Salda(
            Voce(TipoVoceDareAvere.Credito, "Luca", new string('a', 150)),
            Voce(TipoVoceDareAvere.Credito, "Luca", new string('b', 150), giorno: 2));

        Assert.Equal(Movimento.LunghezzaDescrizione, movimento.Descrizione!.Length);
    }

    [Fact]
    public void Il_riallineamento_ricalcola_importo_descrizione_e_quota_personale()
    {
        var cena = Voce(TipoVoceDareAvere.Debito, "Paolo", "Cena", 50m);
        var regalo = Voce(TipoVoceDareAvere.Debito, "Paolo", "Regalo", 20m, giorno: 2);
        var movimento = Salda(cena, regalo);
        movimento.PagatoDaUtenteId = 3;
        movimento.Divisione = DivisioneSpesa.Personale;
        movimento.Quote.Add(new QuotaMovimento { UtenteId = 3, Importo = 70m });

        VoceDareAvere.RiallineaMovimento(movimento, [cena]);

        Assert.Equal(50m, movimento.Importo);
        Assert.Equal("Debito verso Paolo – Cena", movimento.Descrizione);
        Assert.Equal(50m, Assert.Single(movimento.Quote).Importo);
        Assert.Equal(3, movimento.PagatoDaUtenteId);
        Assert.Equal(Febbraio10, movimento.Data);
    }

    [Fact]
    public void Il_riallineamento_di_un_movimento_senza_divisione_non_crea_quote()
    {
        var cena = Voce(TipoVoceDareAvere.Credito, "Luca", "Cena", 35m);
        var movimento = Salda(cena, Voce(TipoVoceDareAvere.Credito, "Luca", "Taxi", 15m, giorno: 2));

        VoceDareAvere.RiallineaMovimento(movimento, [cena]);

        Assert.Equal(35m, movimento.Importo);
        Assert.Equal("Credito da Luca – Cena", movimento.Descrizione);
        Assert.Null(movimento.Divisione);
        Assert.Empty(movimento.Quote);
    }
}
