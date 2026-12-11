namespace Casa.Domain;

public class Abitazione : Entita
{
    public const string NomePrimaAbitazione = "Casa mia";
    public const int LunghezzaNome = 60;
    public const int LunghezzaIndirizzo = 200;

    public required string Nome { get; set; }
    public string? Indirizzo { get; set; }

    /// <summary>Ripartizione delle spese tra i membri (conti tra membri).</summary>
    public bool RipartizioneAttiva { get; set; }

    /// <summary>Data da cui le uscite entrano nella ripartizione; obbligatoria se attiva.</summary>
    public DateOnly? RipartizioneDal { get; set; }

    /// <summary>Categoria di uscita dei debiti saldati (dare/avere).</summary>
    public int? CategoriaDebitiId { get; set; }

    /// <summary>Categoria di entrata dei crediti incassati (dare/avere).</summary>
    public int? CategoriaCreditiId { get; set; }

    public List<MembroAbitazione> Membri { get; set; } = [];
}
