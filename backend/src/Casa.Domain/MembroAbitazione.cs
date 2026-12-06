namespace Casa.Domain;

/// <summary>Appartenenza di un utente a un'abitazione, con il suo ruolo.</summary>
public class MembroAbitazione : Entita
{
    public int AbitazioneId { get; set; }
    public Abitazione Abitazione { get; set; } = null!;

    public int UtenteId { get; set; }
    public Utente Utente { get; set; } = null!;

    public RuoloAbitazione Ruolo { get; set; }
}
