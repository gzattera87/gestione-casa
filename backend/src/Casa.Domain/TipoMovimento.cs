namespace Casa.Domain;

/// <summary>
/// Verso del denaro. Le categorie sono solo di entrata o di uscita; il giroconto sposta
/// denaro tra due modalità di pagamento e non è né entrata né uscita.
/// </summary>
public enum TipoMovimento : short
{
    Entrata = 1,
    Uscita = 2,
    Giroconto = 3,
}
