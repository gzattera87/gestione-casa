namespace Casa.Domain;

/// <summary>
/// Fornitore o esercente (dove): supermercato, negozio, gestore di luce, gas, internet...
/// Condiviso dai membri dell'abitazione; si disattiva invece di cancellarsi se è usato.
/// </summary>
public class Fornitore : Entita, IDiAbitazione
{
    public const int LunghezzaNome = 80;
    public const int LunghezzaNote = 500;

    public int AbitazioneId { get; set; }
    public required string Nome { get; set; }
    public string? Note { get; set; }
    public bool Attiva { get; set; } = true;
}
