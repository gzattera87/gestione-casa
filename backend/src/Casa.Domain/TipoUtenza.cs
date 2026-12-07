namespace Casa.Domain;

/// <summary>Natura della fornitura: determina l'unità di misura proposta e l'icona.</summary>
public enum TipoUtenza : short
{
    Luce = 1,
    Gas = 2,
    Acqua = 3,
    Internet = 4,
    Telefono = 5,
    Rifiuti = 6,
    Condominio = 7,
    Altro = 99,
}
