namespace Casa.Domain;

/// <summary>Strumento con cui si paga o si incassa (con cosa): conto, carta, contanti...</summary>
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

    /// <summary>Per una carta: il conto su cui viene addebitata (opzionale).</summary>
    public int? ContoAddebitoId { get; set; }
    public ModalitaPagamento? ContoAddebito { get; set; }

    /// <summary>Saldo alla <see cref="DataSaldoIniziale"/>; può essere negativo.</summary>
    public decimal SaldoIniziale { get; set; }
    public DateOnly? DataSaldoIniziale { get; set; }

    public string? Icona { get; set; }
    public short Ordine { get; set; }
    public bool Predefinita { get; set; }
    public bool Attiva { get; set; } = true;
}
