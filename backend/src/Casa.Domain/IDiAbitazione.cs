namespace Casa.Domain;

/// <summary>
/// Entità di dominio che appartiene a un'abitazione. Il DbContext applica a queste
/// entità il filtro sull'abitazione corrente e ne controlla l'AbitazioneId al salvataggio.
/// </summary>
public interface IDiAbitazione
{
    int AbitazioneId { get; set; }
}
