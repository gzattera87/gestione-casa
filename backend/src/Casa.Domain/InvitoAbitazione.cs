namespace Casa.Domain;

/// <summary>
/// Invito a entrare in un'abitazione con un ruolo. Il <see cref="Codice"/> è un segreto
/// casuale che compare nel link: serve solo a trovare l'invito, non è una chiave.
/// Valido fino a <see cref="ScadeIl"/>, utilizzabile una sola volta, revocabile.
/// </summary>
public class InvitoAbitazione : Entita, IDiAbitazione
{
    public const int LunghezzaCodice = 32;
    public static readonly TimeSpan Validita = TimeSpan.FromDays(7);

    public int AbitazioneId { get; set; }
    public Abitazione Abitazione { get; set; } = null!;

    public required string Codice { get; set; }
    public RuoloAbitazione Ruolo { get; set; }

    public int CreatoDaUtenteId { get; set; }
    public Utente CreatoDa { get; set; } = null!;

    public DateTimeOffset ScadeIl { get; set; }

    public int? UsatoDaUtenteId { get; set; }
    public Utente? UsatoDa { get; set; }
    public DateTimeOffset? UsatoIl { get; set; }

    public DateTimeOffset? RevocatoIl { get; set; }

    public bool Valido(DateTimeOffset adesso) => UsatoIl is null && RevocatoIl is null && ScadeIl > adesso;
}
