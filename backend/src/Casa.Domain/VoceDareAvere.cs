namespace Casa.Domain;

/// <summary>
/// Debito o credito verso terzi. È personale: la vede e la gestisce solo il membro che l'ha registrata
/// (<see cref="CreatoDaUtenteId"/>). È saldata quando ha il movimento collegato; data e modalità del
/// saldo sono quelle del movimento.
/// </summary>
public class VoceDareAvere : Entita, IDiAbitazione
{
    public const int LunghezzaControparte = 80;
    public const int LunghezzaDescrizione = 200;

    public int AbitazioneId { get; set; }
    public TipoVoceDareAvere Tipo { get; set; }

    /// <summary>Nome a testo libero di chi deve avere o dare.</summary>
    public string Controparte { get; set; } = "";

    /// <summary>Sempre positivo: il verso lo dà il tipo.</summary>
    public decimal Importo { get; set; }

    /// <summary>Data in cui è nato il debito o il credito.</summary>
    public DateOnly Data { get; set; }

    public string? Descrizione { get; set; }

    public int? MovimentoId { get; set; }
    public Movimento? Movimento { get; set; }

    /// <summary>Proprietario della voce.</summary>
    public int CreatoDaUtenteId { get; set; }
    public Utente CreatoDa { get; set; } = null!;

    /// <summary>
    /// Movimento di saldo per l'importo intero: uscita per un debito, entrata per un credito,
    /// registrato dal proprietario e senza fornitore.
    /// </summary>
    public Movimento CreaMovimento(DateOnly data, int modalitaPagamentoId, int categoriaId) => new()
    {
        AbitazioneId = AbitazioneId,
        Tipo = Tipo == TipoVoceDareAvere.Debito ? TipoMovimento.Uscita : TipoMovimento.Entrata,
        Data = data,
        Importo = Importo,
        CategoriaId = categoriaId,
        ModalitaPagamentoId = modalitaPagamentoId,
        CreatoDaUtenteId = CreatoDaUtenteId,
        Descrizione = DescrizioneMovimento(),
    };

    /// <summary>"Debito verso Paolo" o "Credito da Luca – Cena pizzeria", entro la lunghezza del movimento.</summary>
    private string DescrizioneMovimento()
    {
        var testo = Tipo == TipoVoceDareAvere.Debito ? $"Debito verso {Controparte}" : $"Credito da {Controparte}";
        if (!string.IsNullOrWhiteSpace(Descrizione))
        {
            testo += $" – {Descrizione}";
        }
        return testo.Length <= Movimento.LunghezzaDescrizione ? testo : testo[..Movimento.LunghezzaDescrizione];
    }
}
