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

    /// <summary>Dove si è speso o da chi si è incassato (opzionale); mai per i giroconti.</summary>
    public int? FornitoreId { get; set; }
    public Fornitore? Fornitore { get; set; }

    /// <summary>Membro che ha registrato il movimento; resta anche se lascia l'abitazione.</summary>
    public int CreatoDaUtenteId { get; set; }
    public Utente CreatoDa { get; set; } = null!;

    public string? Descrizione { get; set; }

    /// <summary>
    /// Chiave generata dal client per il tentativo di creazione (idempotenza, anche offline):
    /// identificativo esterno UNIQUE per abitazione, mai usato come chiave o nelle rotte.
    /// </summary>
    public Guid? ChiaveClient { get; set; }

    /// <summary>Ricorrenza che ha generato il movimento (null per i movimenti inseriti a mano).</summary>
    public int? MovimentoRicorrenteId { get; set; }
    public MovimentoRicorrente? MovimentoRicorrente { get; set; }

    /// <summary>
    /// Data prevista dell'occorrenza generata: resta anche se l'utente cambia <see cref="Data"/>,
    /// e con <see cref="MovimentoRicorrenteId"/> garantisce che l'occorrenza sia registrata una volta sola.
    /// </summary>
    public DateOnly? DataOccorrenza { get; set; }

    /// <summary>Bolletta pagata con questo movimento: si modifica o elimina solo dalla bolletta.</summary>
    public Bolletta? Bolletta { get; set; }

    /// <summary>Membro che ha pagato l'uscita; null = soldi comuni (o uscita fuori dalla ripartizione).</summary>
    public int? PagatoDaUtenteId { get; set; }
    public Utente? PagatoDa { get; set; }

    /// <summary>Null se il movimento non entra nella ripartizione (sempre per entrate e giroconti).</summary>
    public DivisioneSpesa? Divisione { get; set; }

    /// <summary>Quote dei membri fissate al salvataggio; vuote se <see cref="Divisione"/> è null.</summary>
    public List<QuotaMovimento> Quote { get; set; } = [];

    /// <summary>Voci dare/avere saldate con questo movimento: si elimina solo annullando il saldo.</summary>
    public List<VoceDareAvere> VociDareAvere { get; set; } = [];
}
