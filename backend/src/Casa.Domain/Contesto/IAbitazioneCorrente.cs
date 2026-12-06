namespace Casa.Domain.Contesto;

/// <summary>Abitazione della rotta corrente, valorizzata dopo la verifica di appartenenza.</summary>
public interface IAbitazioneCorrente
{
    bool Impostata { get; }
    int Id { get; }
    RuoloAbitazione Ruolo { get; }
}
