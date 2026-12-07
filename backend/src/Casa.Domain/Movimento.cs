namespace Casa.Domain;

/// <summary>
/// Entrata, uscita o giroconto dell'abitazione. Il giroconto ha la modalità di destinazione
/// e nessuna categoria; entrate e uscite hanno la categoria e nessuna destinazione.
/// </summary>
public class Movimento : Entita, IDiAbitazione
{
    public const int LunghezzaDescrizione = 200;

    public int AbitazioneId { get; set; }
    public TipoMovimento Tipo { get; set; }
    public DateOnly Data { get; set; }

    /// <summary>Sempre positivo: il segno lo dà il tipo.</summary>
    public decimal Importo { get; set; }

    public int? CategoriaId { get; set; }
    public Categoria? Categoria { get; set; }

    /// <summary>Modalità usata; per il giroconto è l'origine.</summary>
    public int ModalitaPagamentoId { get; set; }
    public ModalitaPagamento ModalitaPagamento { get; set; } = null!;

    public int? ModalitaDestinazioneId { get; set; }
    public ModalitaPagamento? ModalitaDestinazione { get; set; }

    /// <summary>Membro che ha registrato il movimento; resta anche se lascia l'abitazione.</summary>
    public int CreatoDaUtenteId { get; set; }
    public Utente CreatoDa { get; set; } = null!;

    public string? Descrizione { get; set; }

    /// <summary>Bolletta pagata con questo movimento: si modifica o elimina solo dalla bolletta.</summary>
    public Bolletta? Bolletta { get; set; }
}
