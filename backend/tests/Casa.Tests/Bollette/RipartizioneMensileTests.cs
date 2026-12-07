using Casa.Domain;

namespace Casa.Tests.Bollette;

// 4.4 — RipartizioneMensile su periodo bimestrale e a cavallo d'anno (funzione pura, senza database)
public sealed class RipartizioneMensileTests
{
    [Fact]
    public void Bimestrale_si_ripartisce_sui_due_mesi_in_proporzione_ai_giorni()
    {
        // Novembre 30 giorni, dicembre 31: 61 giorni in tutto.
        var quote = RipartizioneMensile.Calcola(new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 31), 118.60m);

        Assert.Equal(
            [new QuotaMensile(2026, 11, 30, 58.33m), new QuotaMensile(2026, 12, 31, 60.27m)],
            quote);
        Assert.Equal(118.60m, quote.Sum(q => q.Importo));
    }

    [Fact]
    public void A_cavallo_d_anno_usa_i_mesi_degli_anni_giusti()
    {
        var quote = RipartizioneMensile.Calcola(new DateOnly(2026, 12, 15), new DateOnly(2027, 2, 15), 100m);

        Assert.Equal([(2026, 12, 17), (2027, 1, 31), (2027, 2, 15)], quote.Select(q => (q.Anno, q.Mese, q.Giorni)));
        Assert.Equal(100m, quote.Sum(q => q.Importo));
        Assert.Equal(26.98m, quote[0].Importo); // 100 × 17/63
        Assert.Equal(49.21m, quote[1].Importo); // 100 × 31/63
        Assert.Equal(23.81m, quote[2].Importo); // resto
    }

    [Fact]
    public void Periodo_in_un_solo_mese_e_conguaglio_negativo()
    {
        var quote = RipartizioneMensile.Calcola(new Bolletta
        {
            PeriodoDal = new DateOnly(2027, 3, 1),
            PeriodoAl = new DateOnly(2027, 3, 1),
            Importo = -12.34m,
        });

        Assert.Equal([new QuotaMensile(2027, 3, 1, -12.34m)], quote);
    }

    [Fact]
    public void Periodo_rovesciato_e_un_errore()
    {
        Assert.Throws<ArgumentException>(() =>
            RipartizioneMensile.Calcola(new DateOnly(2027, 3, 2), new DateOnly(2027, 3, 1), 10m));
    }
}

// 4.3 — Stato: in scadenza (7 gg), scaduta, pagata
public sealed class StatoBollettaTests
{
    private static readonly DateOnly Oggi = new(2027, 1, 10);

    [Theory]
    [InlineData("2027-01-09", null, StatoBolletta.Scaduta)]
    [InlineData("2027-01-10", null, StatoBolletta.InScadenza)]
    [InlineData("2027-01-17", null, StatoBolletta.InScadenza)]
    [InlineData("2027-01-18", null, StatoBolletta.DaPagare)]
    [InlineData("2027-01-09", "2027-01-05", StatoBolletta.Pagata)]
    [InlineData("2027-02-28", "2027-01-05", StatoBolletta.Pagata)]
    public void Stato_da_scadenza_e_pagamento(string scadenza, string? pagamento, StatoBolletta atteso)
    {
        var stato = Bolletta.CalcolaStato(
            DateOnly.Parse(scadenza, System.Globalization.CultureInfo.InvariantCulture),
            pagamento is null ? null : DateOnly.Parse(pagamento, System.Globalization.CultureInfo.InvariantCulture),
            Oggi);

        Assert.Equal(atteso, stato);
    }

    [Fact]
    public void Costo_unitario_con_quattro_decimali_e_nullo_senza_consumo()
    {
        Assert.Equal(0.2824m, Bolletta.CalcolaCostoUnitario(118.60m, 420m));
        Assert.Null(Bolletta.CalcolaCostoUnitario(29.90m, null));
        Assert.Null(Bolletta.CalcolaCostoUnitario(29.90m, 0m));
    }
}
