using Casa.Domain;

namespace Casa.Tests.DareAvere;

// dare-avere — Saldo di una voce: verso, importo e descrizione del movimento generato.
public sealed class MovimentoDiSaldoTests
{
    private static readonly DateOnly Febbraio10 = new(2027, 2, 10);

    private static VoceDareAvere Voce(TipoVoceDareAvere tipo, string controparte, string? descrizione = null) => new()
    {
        AbitazioneId = 7,
        CreatoDaUtenteId = 3,
        Tipo = tipo,
        Controparte = controparte,
        Importo = 50m,
        Data = new DateOnly(2027, 2, 1),
        Descrizione = descrizione,
    };

    [Fact]
    public void Un_debito_genera_un_uscita_del_proprietario()
    {
        var movimento = Voce(TipoVoceDareAvere.Debito, "Paolo").CreaMovimento(Febbraio10, 4, 9);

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
        var movimento = Voce(TipoVoceDareAvere.Credito, "Luca", "Cena pizzeria").CreaMovimento(Febbraio10, 4, 9);

        Assert.Equal(TipoMovimento.Entrata, movimento.Tipo);
        Assert.Equal("Credito da Luca – Cena pizzeria", movimento.Descrizione);
    }

    [Fact]
    public void La_descrizione_e_troncata_alla_lunghezza_del_movimento()
    {
        var voce = Voce(TipoVoceDareAvere.Credito, new string('a', 80), new string('b', 200));

        var movimento = voce.CreaMovimento(Febbraio10, 4, 9);

        Assert.Equal(Movimento.LunghezzaDescrizione, movimento.Descrizione!.Length);
        Assert.StartsWith("Credito da aaa", movimento.Descrizione);
    }
}
