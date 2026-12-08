namespace Casa.Domain;

/// <summary>Unità di ripetizione di un movimento ricorrente: ogni N settimane, mesi o anni.</summary>
public enum FrequenzaRicorrenza : short
{
    Settimanale = 1,
    Mensile = 2,
    Annuale = 3,
}
