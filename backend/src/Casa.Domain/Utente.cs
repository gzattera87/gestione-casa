namespace Casa.Domain;

public class Utente : Entita
{
    /// <summary>UID Firebase: identificativo esterno, univoco ma mai usato come chiave.</summary>
    public required string FirebaseUid { get; set; }
    public required string Email { get; set; }
    public string? NomeVisualizzato { get; set; }

    public List<MembroAbitazione> Membri { get; set; } = [];
}
