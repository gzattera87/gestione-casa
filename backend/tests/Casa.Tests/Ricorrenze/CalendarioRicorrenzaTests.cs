using Casa.Domain;
using Microsoft.Extensions.Time.Testing;

namespace Casa.Tests.Ricorrenze;

/// <summary>Calcolo delle date delle occorrenze (funzione pura, senza database).</summary>
public sealed class CalendarioRicorrenzaTests
{
    private static List<DateOnly> Occorrenze(DateOnly inizio, FrequenzaRicorrenza frequenza, int intervallo, params int[] indici) =>
        indici.Select(n => CalendarioRicorrenza.Occorrenza(inizio, frequenza, intervallo, n)).ToList();

    [Fact]
    public void Fine_mese_cade_l_ultimo_giorno_e_torna_al_31()
    {
        var date = Occorrenze(new DateOnly(2027, 1, 31), FrequenzaRicorrenza.Mensile, 1, 0, 1, 2, 3);

        Assert.Equal(
            [new DateOnly(2027, 1, 31), new DateOnly(2027, 2, 28), new DateOnly(2027, 3, 31), new DateOnly(2027, 4, 30)],
            date);
    }

    [Fact]
    public void Ogni_tre_mesi()
    {
        var date = Occorrenze(new DateOnly(2027, 1, 10), FrequenzaRicorrenza.Mensile, 3, 0, 1, 2);

        Assert.Equal([new DateOnly(2027, 1, 10), new DateOnly(2027, 4, 10), new DateOnly(2027, 7, 10)], date);
    }

    [Fact]
    public void Annuale_dal_29_febbraio()
    {
        var inizio = new DateOnly(2028, 2, 29);

        Assert.Equal(new DateOnly(2029, 2, 28), CalendarioRicorrenza.Occorrenza(inizio, FrequenzaRicorrenza.Annuale, 1, 1));
        Assert.Equal(new DateOnly(2032, 2, 29), CalendarioRicorrenza.Occorrenza(inizio, FrequenzaRicorrenza.Annuale, 1, 4));
    }

    [Fact]
    public void Settimanale_ogni_due_settimane()
    {
        var date = Occorrenze(new DateOnly(2027, 1, 4), FrequenzaRicorrenza.Settimanale, 2, 0, 1, 2);

        Assert.Equal([new DateOnly(2027, 1, 4), new DateOnly(2027, 1, 18), new DateOnly(2027, 2, 1)], date);
    }

    [Fact]
    public void Prossime_date_rispettano_il_numero_di_occorrenze_e_i_salti()
    {
        var rata = new MovimentoRicorrente
        {
            Nome = "Rata divano",
            Frequenza = FrequenzaRicorrenza.Mensile,
            Intervallo = 1,
            DataInizio = new DateOnly(2027, 2, 15),
            NumeroOccorrenze = 2,
        };
        rata.AggiornaProssima();

        rata.Salta();

        Assert.Equal([new DateOnly(2027, 3, 15), new DateOnly(2027, 4, 15)], rata.ProssimeDate(3));
    }

    [Fact]
    public void Prossime_date_si_fermano_alla_data_di_fine()
    {
        var palestra = new MovimentoRicorrente
        {
            Nome = "Palestra",
            Frequenza = FrequenzaRicorrenza.Mensile,
            Intervallo = 1,
            DataInizio = new DateOnly(2027, 1, 1),
            DataFine = new DateOnly(2027, 2, 1),
        };
        palestra.AggiornaProssima();

        Assert.Equal([new DateOnly(2027, 1, 1), new DateOnly(2027, 2, 1)], palestra.ProssimeDate(3));
        Assert.Equal(2, palestra.Arretrati(new DateOnly(2027, 12, 31)));
    }

    [Fact]
    public void Oggi_e_la_data_italiana()
    {
        // 23:30 UTC del 31 dicembre è già il 1° gennaio in Italia.
        var tempo = new FakeTimeProvider(new DateTimeOffset(2026, 12, 31, 23, 30, 0, TimeSpan.Zero));

        Assert.Equal(new DateOnly(2027, 1, 1), Calendario.OggiItalia(tempo));
    }
}

