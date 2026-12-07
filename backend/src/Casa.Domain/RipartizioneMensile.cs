namespace Casa.Domain;

/// <summary>Parte dell'importo di una bolletta che compete a un mese.</summary>
public sealed record QuotaMensile(int Anno, int Mese, int Giorni, decimal Importo);

/// <summary>
/// Ripartisce l'importo di una bolletta sui mesi del periodo di competenza, in proporzione
/// ai giorni (estremi inclusi). Le quote sono arrotondate al centesimo e l'ultima assorbe
/// l'arrotondamento, così la somma è sempre uguale all'importo.
/// </summary>
public static class RipartizioneMensile
{
    public static IReadOnlyList<QuotaMensile> Calcola(Bolletta bolletta) =>
        Calcola(bolletta.PeriodoDal, bolletta.PeriodoAl, bolletta.Importo);

    public static IReadOnlyList<QuotaMensile> Calcola(DateOnly dal, DateOnly al, decimal importo)
    {
        if (al < dal)
        {
            throw new ArgumentException("La fine del periodo precede l'inizio.", nameof(al));
        }

        var giorniTotali = al.DayNumber - dal.DayNumber + 1;
        var quote = new List<QuotaMensile>();
        var ripartito = 0m;
        var inizio = dal;

        while (inizio <= al)
        {
            var fineMese = new DateOnly(inizio.Year, inizio.Month, DateTime.DaysInMonth(inizio.Year, inizio.Month));
            var fine = fineMese < al ? fineMese : al;
            var giorni = fine.DayNumber - inizio.DayNumber + 1;

            var quota = fine == al
                ? importo - ripartito
                : Math.Round(importo * giorni / giorniTotali, 2, MidpointRounding.AwayFromZero);
            ripartito += quota;
            quote.Add(new QuotaMensile(inizio.Year, inizio.Month, giorni, quota));

            inizio = fine.AddDays(1);
        }

        return quote;
    }
}
