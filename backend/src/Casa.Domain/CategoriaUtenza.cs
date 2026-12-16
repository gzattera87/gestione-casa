namespace Casa.Domain;

/// <summary>
/// Classificazione configurabile delle utenze (es. "Spesa energetica"), distinta dalle categorie
/// dei movimenti. Si disattiva invece di cancellarsi se è assegnata a un'utenza.
/// </summary>
public class CategoriaUtenza : Entita, IDiAbitazione
{
    public const int LunghezzaNome = 60;

    /// <summary>Categoria creata in ogni abitazione.</summary>
    public const string SpesaEnergetica = "Spesa energetica";

    public int AbitazioneId { get; set; }
    public required string Nome { get; set; }
    public bool Attiva { get; set; } = true;
}
