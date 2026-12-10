namespace Casa.Domain;

/// <summary>
/// Conto (dove sono i soldi): conto corrente personale, cointestato o comune della casa.
/// Le modalità di pagamento si collegano a un conto, che ne somma i movimenti nel saldo.
/// Senza intestatari è comune, con uno è personale, con più di uno è cointestato.
/// </summary>
public class Conto : Entita, IDiAbitazione
{
    public const int LunghezzaNome = 60;
    public const int LunghezzaIstituto = 80;
    public const int LunghezzaIcona = 40;

    public int AbitazioneId { get; set; }
    public required string Nome { get; set; }
    public string? Istituto { get; set; }

    /// <summary>Saldo alla <see cref="DataSaldoIniziale"/>; può essere negativo.</summary>
    public decimal SaldoIniziale { get; set; }
    public DateOnly? DataSaldoIniziale { get; set; }

    public string? Icona { get; set; }
    public short Ordine { get; set; }
    public bool Attivo { get; set; } = true;

    public List<IntestatarioConto> Intestatari { get; set; } = [];

    /// <summary>Modalità di pagamento collegate al conto.</summary>
    public List<ModalitaPagamento> Modalita { get; set; } = [];
}
