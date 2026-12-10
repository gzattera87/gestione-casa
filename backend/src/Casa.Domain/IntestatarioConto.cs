namespace Casa.Domain;

/// <summary>Membro (o ex membro) intestatario di un conto.</summary>
public class IntestatarioConto : Entita, IDiAbitazione
{
    public int AbitazioneId { get; set; }

    public int ContoId { get; set; }
    public Conto Conto { get; set; } = null!;

    public int UtenteId { get; set; }
    public Utente Utente { get; set; } = null!;
}
