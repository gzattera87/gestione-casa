namespace Casa.Domain;

/// <summary>
/// Denaro dato da un membro a un altro per pareggiare i conti. Non è un movimento della casa:
/// cambia solo i saldi tra i membri.
/// </summary>
public class Regolamento : Entita, IDiAbitazione
{
    public const int LunghezzaNota = 200;

    public int AbitazioneId { get; set; }

    public int DaUtenteId { get; set; }
    public Utente Da { get; set; } = null!;

    public int AUtenteId { get; set; }
    public Utente A { get; set; } = null!;

    public decimal Importo { get; set; }
    public DateOnly Data { get; set; }
    public string? Nota { get; set; }

    public int CreatoDaUtenteId { get; set; }
    public Utente CreatoDa { get; set; } = null!;
}
