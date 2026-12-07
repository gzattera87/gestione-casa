namespace Casa.Domain;

public class Abitazione : Entita
{
    public const string NomePrimaAbitazione = "Casa mia";
    public const int LunghezzaNome = 60;
    public const int LunghezzaIndirizzo = 200;

    public required string Nome { get; set; }
    public string? Indirizzo { get; set; }

    public List<MembroAbitazione> Membri { get; set; } = [];
}
