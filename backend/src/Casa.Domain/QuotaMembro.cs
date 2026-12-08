namespace Casa.Domain;

/// <summary>Peso predefinito di un membro nella divisione delle spese dell'abitazione.</summary>
public class QuotaMembro : Entita, IDiAbitazione
{
    public const int PesoMassimo = 100;

    public int AbitazioneId { get; set; }

    public int UtenteId { get; set; }
    public Utente Utente { get; set; } = null!;

    /// <summary>Da 0 a <see cref="PesoMassimo"/>; 0 = non partecipa alle spese divise in parti.</summary>
    public short Peso { get; set; }
}
