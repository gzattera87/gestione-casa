namespace Casa.Domain;

/// <summary>Lista della spesa dell'abitazione, condivisa tra i membri (es. "Supermercato", "Ferramenta").</summary>
public class ListaSpesa : Entita, IDiAbitazione
{
    public const int LunghezzaNome = 50;

    public int AbitazioneId { get; set; }

    /// <summary>Unico nell'abitazione senza distinzione di maiuscole, salvato senza spazi ai lati.</summary>
    public required string Nome { get; set; }

    public int CreatoDaUtenteId { get; set; }
    public Utente CreatoDa { get; set; } = null!;

    public List<ArticoloSpesa> Articoli { get; set; } = [];
}
