namespace Casa.Domain;

/// <summary>Base di ogni entità: chiave identity e colonne di audit valorizzate dal DbContext.</summary>
public abstract class Entita
{
    public int Id { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
