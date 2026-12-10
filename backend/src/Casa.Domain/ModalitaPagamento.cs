namespace Casa.Domain;

/// <summary>Strumento con cui si paga o si incassa (con cosa): bonifico, carta, contanti...</summary>
public class ModalitaPagamento : Entita, IDiAbitazione
{
    public const int LunghezzaNome = 60;
    public const int LunghezzaIcona = 40;

    public int AbitazioneId { get; set; }
    public required string Nome { get; set; }
    public TipoModalita Tipo { get; set; }

    /// <summary>Membro dell'abitazione a cui la modalità è intestata (opzionale).</summary>
    public int? TitolareUtenteId { get; set; }
    public Utente? Titolare { get; set; }

    /// <summary>Conto su cui la modalità muove i soldi (opzionale): il saldo è del conto.</summary>
    public int? ContoId { get; set; }
    public Conto? Conto { get; set; }

    public string? Icona { get; set; }
    public short Ordine { get; set; }
    public bool Predefinita { get; set; }
    public bool Attiva { get; set; } = true;
}
