namespace Casa.Domain;

/// <summary>
/// Parte di un'uscita ripartita a carico di un membro, fissata al salvataggio del movimento:
/// cambiare i pesi in seguito non la modifica. La somma delle quote è l'importo del movimento.
/// </summary>
public class QuotaMovimento : Entita, IDiAbitazione
{
    public int AbitazioneId { get; set; }

    public int MovimentoId { get; set; }
    public Movimento Movimento { get; set; } = null!;

    public int UtenteId { get; set; }
    public Utente Utente { get; set; } = null!;

    public decimal Importo { get; set; }
}
