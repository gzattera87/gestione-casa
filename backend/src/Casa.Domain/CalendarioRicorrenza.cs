namespace Casa.Domain;

/// <summary>
/// Date delle occorrenze di una ricorrenza. Ogni occorrenza si calcola dalla data di inizio e non
/// dalla precedente: una ricorrenza del 31 cade il 30 (o il 28/29) nei mesi più corti e torna al 31
/// quando il mese lo consente, senza deriva.
/// </summary>
public static class CalendarioRicorrenza
{
    /// <summary>
    /// L'occorrenza di indice <paramref name="n"/> (0 = <paramref name="inizio"/>).
    /// Mensile e annuale usano l'ultimo giorno del mese se il giorno di inizio non esiste
    /// (es. 29/02 → 28/02 negli anni non bisestili).
    /// </summary>
    public static DateOnly Occorrenza(DateOnly inizio, FrequenzaRicorrenza frequenza, int intervallo, int n)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(intervallo, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(n);

        return frequenza switch
        {
            FrequenzaRicorrenza.Settimanale => inizio.AddDays(7 * intervallo * n),
            FrequenzaRicorrenza.Mensile => inizio.AddMonths(intervallo * n),
            FrequenzaRicorrenza.Annuale => inizio.AddYears(intervallo * n),
            _ => throw new ArgumentOutOfRangeException(nameof(frequenza), frequenza, "Frequenza non valida."),
        };
    }
}
