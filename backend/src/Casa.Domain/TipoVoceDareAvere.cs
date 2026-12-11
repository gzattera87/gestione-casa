namespace Casa.Domain;

/// <summary>Debito = soldi che devo a qualcuno; Credito = soldi che mi devono.</summary>
public enum TipoVoceDareAvere : short
{
    Debito = 1,
    Credito = 2,
}
