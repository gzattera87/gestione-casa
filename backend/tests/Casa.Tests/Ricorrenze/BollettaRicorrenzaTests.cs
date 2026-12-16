using Casa.Domain;

namespace Casa.Tests.Ricorrenze;

/// <summary>Bolletta generata da una ricorrenza collegata a un'utenza (dominio, senza database).</summary>
public sealed class BollettaRicorrenzaTests
{
    private const int CategoriaUtenze = 42;

    private static MovimentoRicorrente Internet(
        DateOnly inizio,
        FrequenzaRicorrenza frequenza = FrequenzaRicorrenza.Mensile,
        int intervallo = 1,
        DateOnly? fine = null,
        short? occorrenze = null)
    {
        var ricorrenza = new MovimentoRicorrente
        {
            Id = 7,
            AbitazioneId = 1,
            Nome = "Internet",
            Tipo = TipoMovimento.Uscita,
            Importo = 29.90m,
            ModalitaPagamentoId = 3,
            UtenzaId = 5,
            Frequenza = frequenza,
            Intervallo = (short)intervallo,
            DataInizio = inizio,
            DataFine = fine,
            NumeroOccorrenze = occorrenze,
            CreatoDaUtenteId = 9,
        };
        ricorrenza.RipartiDaInizio();
        return ricorrenza;
    }

    private static Utenza Fibra(bool pagamentoAutomatico = false) =>
        new() { Id = 5, AbitazioneId = 1, Nome = "Fibra casa", FornitoreId = 11, PagamentoAutomatico = pagamentoAutomatico };

    private static List<(DateOnly Dal, DateOnly Al)> Periodi(MovimentoRicorrente ricorrenza, int quante) =>
        Enumerable.Range(0, quante)
            .Select(_ => ricorrenza.GeneraBollettaProssima(Fibra(), CategoriaUtenze))
            .Select(b => (b.PeriodoDal, b.PeriodoAl))
            .ToList();

    [Fact]
    public void Utenza_senza_pagamento_automatico_genera_una_bolletta_da_pagare()
    {
        var ricorrenza = Internet(new DateOnly(2027, 2, 1));

        var bolletta = ricorrenza.GeneraBollettaProssima(Fibra(), CategoriaUtenze);
        Assert.False(bolletta.Conguaglio);
        Assert.Null(bolletta.QuotaConguaglio);

        Assert.Equal((5, 29.90m, new DateOnly(2027, 2, 1)), (bolletta.UtenzaId, bolletta.Importo, bolletta.DataScadenza));
        Assert.Equal((new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 28)), (bolletta.PeriodoDal, bolletta.PeriodoAl));
        Assert.Equal((7, new DateOnly(2027, 2, 1), 9), (bolletta.MovimentoRicorrenteId!.Value, bolletta.DataOccorrenza!.Value, bolletta.CreatoDaUtenteId));
        Assert.Null(bolletta.DataPagamento);
        Assert.Null(bolletta.Movimento);
        Assert.Equal(new DateOnly(2027, 3, 1), ricorrenza.ProssimaData);
    }

    [Fact]
    public void Utenza_con_pagamento_automatico_genera_la_bolletta_pagata_con_il_movimento()
    {
        var ricorrenza = Internet(new DateOnly(2027, 2, 1));

        var bolletta = ricorrenza.GeneraBollettaProssima(Fibra(pagamentoAutomatico: true), CategoriaUtenze);

        Assert.Equal(new DateOnly(2027, 2, 1), bolletta.DataPagamento);
        var movimento = Assert.IsType<Movimento>(bolletta.Movimento);
        Assert.Equal(TipoMovimento.Uscita, movimento.Tipo);
        Assert.Equal((29.90m, new DateOnly(2027, 2, 1)), (movimento.Importo, movimento.Data));
        Assert.Equal((CategoriaUtenze, 3, 11), (movimento.CategoriaId!.Value, movimento.ModalitaPagamentoId, movimento.FornitoreId!.Value));
        Assert.Equal("Bolletta Fibra casa 01/02/2027–28/02/2027", movimento.Descrizione);
        Assert.Equal((7, new DateOnly(2027, 2, 1), 9), (movimento.MovimentoRicorrenteId!.Value, movimento.DataOccorrenza!.Value, movimento.CreatoDaUtenteId));
    }

    [Fact]
    public void Periodo_mensile_fino_al_giorno_prima_della_successiva()
    {
        var periodi = Periodi(Internet(new DateOnly(2027, 1, 15)), 2);

        Assert.Equal(
            [(new DateOnly(2027, 1, 15), new DateOnly(2027, 2, 14)), (new DateOnly(2027, 2, 15), new DateOnly(2027, 3, 14))],
            periodi);
    }

    [Fact]
    public void Periodo_settimanale_e_ogni_due_settimane()
    {
        Assert.Equal(
            (new DateOnly(2027, 1, 4), new DateOnly(2027, 1, 10)),
            Periodi(Internet(new DateOnly(2027, 1, 4), FrequenzaRicorrenza.Settimanale), 1)[0]);
        Assert.Equal(
            (new DateOnly(2027, 1, 4), new DateOnly(2027, 1, 17)),
            Periodi(Internet(new DateOnly(2027, 1, 4), FrequenzaRicorrenza.Settimanale, 2), 1)[0]);
    }

    [Fact]
    public void Periodo_annuale()
    {
        Assert.Equal(
            (new DateOnly(2027, 4, 30), new DateOnly(2028, 4, 29)),
            Periodi(Internet(new DateOnly(2027, 4, 30), FrequenzaRicorrenza.Annuale), 1)[0]);
    }

    [Fact]
    public void Periodo_di_una_ricorrenza_di_fine_mese()
    {
        var periodi = Periodi(Internet(new DateOnly(2027, 1, 31)), 3);

        Assert.Equal(
            [
                (new DateOnly(2027, 1, 31), new DateOnly(2027, 2, 27)),
                (new DateOnly(2027, 2, 28), new DateOnly(2027, 3, 30)),
                (new DateOnly(2027, 3, 31), new DateOnly(2027, 4, 29)),
            ],
            periodi);
    }

    [Fact]
    public void Ultima_occorrenza_con_data_di_fine()
    {
        var ricorrenza = Internet(new DateOnly(2027, 1, 1), fine: new DateOnly(2027, 3, 31));

        var periodi = Periodi(ricorrenza, 3);

        Assert.Equal((new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 31)), periodi[2]);
        Assert.True(ricorrenza.Conclusa);
    }

    [Fact]
    public void Data_di_fine_a_meta_periodo_limita_l_ultima_bolletta()
    {
        var ricorrenza = Internet(new DateOnly(2027, 1, 1), fine: new DateOnly(2027, 3, 15));

        var periodi = Periodi(ricorrenza, 3);

        Assert.Equal((new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 15)), periodi[2]);
    }

    [Fact]
    public void Rate_a_numero_di_occorrenze_contano_le_bollette_ma_non_quelle_saltate()
    {
        var ricorrenza = Internet(new DateOnly(2027, 1, 1), occorrenze: 2);

        ricorrenza.GeneraBollettaProssima(Fibra(), CategoriaUtenze);
        ricorrenza.Salta();
        var ultima = ricorrenza.GeneraBollettaProssima(Fibra(), CategoriaUtenze);

        Assert.Equal(new DateOnly(2027, 3, 1), ultima.DataOccorrenza);
        Assert.Equal(2, ricorrenza.OccorrenzeGenerate);
        Assert.True(ricorrenza.Conclusa);
    }

    [Fact]
    public void Utenza_diversa_da_quella_collegata_non_e_accettata()
    {
        var ricorrenza = Internet(new DateOnly(2027, 1, 1));

        Assert.Throws<InvalidOperationException>(() =>
            ricorrenza.GeneraBollettaProssima(new Utenza { Id = 99, Nome = "Altra" }, CategoriaUtenze));
    }
}
