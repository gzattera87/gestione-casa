using Casa.Domain;

namespace Casa.Tests.Ripartizione;

// 1.1 — CalcoloQuote (funzione pura, senza database)
public sealed class CalcoloQuoteTests
{
    private const int Mario = 1, Anna = 2, Luca = 3;

    [Fact]
    public void Divisione_in_parti_assegna_il_centesimo_residuo_al_resto_maggiore_poi_all_utente_minore()
    {
        var quote = CalcoloQuote.InParti(100m, [new(Luca, 1), new(Anna, 1), new(Mario, 1)]);

        Assert.Equal(
            [new QuotaUtente(Mario, 33.34m), new QuotaUtente(Anna, 33.33m), new QuotaUtente(Luca, 33.33m)],
            quote);
        Assert.Equal(100m, quote.Sum(q => q.Importo));
    }

    [Fact]
    public void Pesi_60_40()
    {
        var quote = CalcoloQuote.InParti(80m, [new(Mario, 3), new(Anna, 2)]);

        Assert.Equal([new QuotaUtente(Mario, 48m), new QuotaUtente(Anna, 32m)], quote);
    }

    [Fact]
    public void I_resti_maggiori_ricevono_i_centesimi_prima_degli_utenti_minori()
    {
        // 0,05 su 1/2: esatti 1,67 e 3,33 centesimi → 1 + 3, il centesimo va al resto 0,67 (Mario).
        var quote = CalcoloQuote.InParti(0.05m, [new(Mario, 1), new(Anna, 2)]);

        Assert.Equal([new QuotaUtente(Mario, 0.02m), new QuotaUtente(Anna, 0.03m)], quote);
    }

    [Fact]
    public void I_pesi_a_zero_non_ricevono_quote()
    {
        var quote = CalcoloQuote.InParti(10m, [new(Mario, 1), new(Anna, 0)]);

        Assert.Equal([new QuotaUtente(Mario, 10m)], quote);
    }

    [Fact]
    public void Tutti_i_pesi_a_zero_non_sono_ammessi()
    {
        Assert.Throws<ArgumentException>(() => CalcoloQuote.InParti(10m, [new(Mario, 0), new(Anna, 0)]));
    }

    [Fact]
    public void Spesa_personale_e_tutta_del_pagatore()
    {
        Assert.Equal([new QuotaUtente(Anna, 30m)], CalcoloQuote.Personale(30m, Anna));
    }

    [Fact]
    public void Personalizzata_con_somma_corretta_e_valida()
    {
        Assert.Null(CalcoloQuote.VerificaPersonalizzate(80m, [new(Mario, 50m), new(Anna, 30m)]));
    }

    [Theory]
    [InlineData(50, 25)]   // somma 75 su 80
    [InlineData(90, -10)]  // quota negativa
    public void Personalizzata_non_valida(decimal mario, decimal anna)
    {
        Assert.NotNull(CalcoloQuote.VerificaPersonalizzate(80m, [new(Mario, mario), new(Anna, anna)]));
    }

    [Fact]
    public void Personalizzata_con_membro_ripetuto_non_e_valida()
    {
        Assert.NotNull(CalcoloQuote.VerificaPersonalizzate(80m, [new(Mario, 40m), new(Mario, 40m)]));
    }

    [Fact]
    public void Proprieta_su_mille_casi_casuali_somma_uguale_all_importo_e_nessuna_quota_negativa()
    {
        var random = new Random(20270101);
        for (var caso = 0; caso < 1000; caso++)
        {
            var importo = random.NextInt64(1, 100_000_000) / 100m;
            var membri = random.Next(1, 8);
            var pesi = Enumerable.Range(1, membri).Select(id => new PesoUtente(id, random.Next(0, 101))).ToList();
            if (pesi.All(p => p.Peso == 0))
            {
                pesi[0] = pesi[0] with { Peso = 1 };
            }

            var quote = CalcoloQuote.InParti(importo, pesi);

            Assert.Equal(importo, quote.Sum(q => q.Importo));
            Assert.All(quote, q => Assert.True(q.Importo >= 0));
            Assert.All(quote, q => Assert.Equal(decimal.Round(q.Importo, 2), q.Importo));
            Assert.Equal(pesi.Count(p => p.Peso > 0), quote.Count);
        }
    }
}

// 1.2 — CalcoloTrasferimenti (funzione pura, senza database)
public sealed class CalcoloTrasferimentiTests
{
    private const int Mario = 1, Anna = 2, Luca = 3;

    [Fact]
    public void Due_membri()
    {
        var trasferimenti = CalcoloTrasferimenti.Calcola([new(Mario, 120m), new(Anna, -120m)]);

        Assert.Equal([new Trasferimento(Anna, Mario, 120m)], trasferimenti);
    }

    [Fact]
    public void Tre_membri()
    {
        var trasferimenti = CalcoloTrasferimenti.Calcola([new(Mario, 90m), new(Anna, -30m), new(Luca, -60m)]);

        Assert.Equal([new Trasferimento(Luca, Mario, 60m), new Trasferimento(Anna, Mario, 30m)], trasferimenti);
    }

    [Fact]
    public void Saldi_gia_a_zero_nessun_trasferimento()
    {
        Assert.Empty(CalcoloTrasferimenti.Calcola([new(Mario, 0m), new(Anna, 0m)]));
        Assert.Empty(CalcoloTrasferimenti.Calcola([]));
    }

    [Fact]
    public void Al_piu_n_meno_uno_trasferimenti_che_pareggiano_i_saldi()
    {
        var random = new Random(42);
        for (var caso = 0; caso < 500; caso++)
        {
            var n = random.Next(2, 9);
            var saldi = Enumerable.Range(1, n - 1)
                .Select(id => new SaldoUtente(id, random.Next(-50_000, 50_001) / 100m))
                .ToList();
            saldi.Add(new SaldoUtente(n, -saldi.Sum(s => s.Saldo)));

            var trasferimenti = CalcoloTrasferimenti.Calcola(saldi);

            Assert.True(trasferimenti.Count <= n - 1);
            Assert.All(trasferimenti, t => Assert.True(t.Importo > 0));
            foreach (var saldo in saldi)
            {
                var ricevuto = trasferimenti.Where(t => t.AUtenteId == saldo.UtenteId).Sum(t => t.Importo);
                var dato = trasferimenti.Where(t => t.DaUtenteId == saldo.UtenteId).Sum(t => t.Importo);
                Assert.Equal(saldo.Saldo, ricevuto - dato);
            }
        }
    }
}
