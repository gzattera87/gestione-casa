namespace Casa.Domain;

/// <summary>Classificazione di entrate e uscite (cosa), condivisa dai membri dell'abitazione.</summary>
public class Categoria : Entita, IDiAbitazione
{
    public const int LunghezzaNome = 60;
    public const int LunghezzaIcona = 40;

    public int AbitazioneId { get; set; }
    public required string Nome { get; set; }
    public TipoMovimento Tipo { get; set; }

    /// <summary>Nome di un'icona Ionicons.</summary>
    public string? Icona { get; set; }

    /// <summary>Colore in formato #RRGGBB.</summary>
    public string? Colore { get; set; }

    public short Ordine { get; set; }

    /// <summary>Categoria usata dalla logica dell'app (es. bollette): non si elimina e non cambia tipo.</summary>
    public bool DiSistema { get; set; }

    public bool Attiva { get; set; } = true;

    /// <summary>Modalità abituale, proposta quando si registra un movimento della categoria (opzionale).</summary>
    public int? ModalitaPagamentoId { get; set; }
    public ModalitaPagamento? ModalitaPagamento { get; set; }

    /// <summary>Fornitore abituale, proposto quando si registra un movimento della categoria (opzionale).</summary>
    public int? FornitoreId { get; set; }
    public Fornitore? Fornitore { get; set; }

    /// <summary>Nasconde l'importo dei movimenti della categoria nell'elenco dei movimenti dell'app.</summary>
    public bool ImportoNascosto { get; set; }

    /// <summary>Soglie di spesa (solo per le categorie di uscita, al massimo quattro).</summary>
    public List<SogliaSpesa> Soglie { get; set; } = [];
}
