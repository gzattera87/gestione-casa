namespace Casa.Domain;

/// <summary>Natura del "contenitore" di denaro di una modalità di pagamento.</summary>
public enum TipoModalita : short
{
    Conto = 1,
    Carta = 2,
    Contanti = 3,
    PortafoglioDigitale = 4,
    Altro = 99,
}
