using Casa.Domain;

namespace Casa.Infrastructure;

/// <summary>
/// Punto di estensione: crea i dati iniziali (es. categorie predefinite) di una nuova
/// abitazione. Viene eseguito nella stessa transazione che crea l'abitazione, con
/// l'abitazione già impostata come corrente. Le change successive ne registrano le implementazioni.
/// </summary>
public interface IDatiInizialiAbitazione
{
    Task CreaAsync(CasaDbContext db, Abitazione abitazione, CancellationToken cancellationToken);
}
