namespace Casa.Domain;

/// <summary>Unità del consumo di una bolletta (Nessuna per forniture a canone, es. internet).</summary>
public enum UnitaMisura : short
{
    Nessuna = 0,
    kWh = 1,
    Smc = 2,
    MetriCubi = 3,
    Litri = 4,
}
