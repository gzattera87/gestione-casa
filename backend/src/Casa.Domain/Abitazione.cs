namespace Casa.Domain;

public class Abitazione : Entita
{
    public const string NomePrimaAbitazione = "Casa mia";

    public required string Nome { get; set; }
    public string? Indirizzo { get; set; }

    public List<MembroAbitazione> Membri { get; set; } = [];
}
