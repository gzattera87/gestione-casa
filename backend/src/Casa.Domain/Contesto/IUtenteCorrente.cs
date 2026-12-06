namespace Casa.Domain.Contesto;

/// <summary>Utente autenticato della richiesta corrente, valorizzato dal provisioning.</summary>
public interface IUtenteCorrente
{
    bool Impostato { get; }
    int Id { get; }
}
