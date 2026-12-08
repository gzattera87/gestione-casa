namespace Casa.Domain;

/// <summary>
/// Soglia di spesa di una categoria di uscita: quando le uscite del periodo (mese o anno solare)
/// raggiungono <see cref="PercentualeAvviso"/>% di <see cref="Importo"/>, il salvataggio restituisce un avviso.
/// </summary>
public class SogliaSpesa : Entita, IDiAbitazione
{
    /// <summary>Soglie al massimo per categoria (applicato dal validatore).</summary>
    public const int MassimoPerCategoria = 4;

    public int AbitazioneId { get; set; }
    public int CategoriaId { get; set; }
    public Categoria? Categoria { get; set; }
    public PeriodoSoglia Periodo { get; set; }
    public decimal Importo { get; set; }

    /// <summary>Percentuale dell'importo (1–100) da cui scatta l'avviso.</summary>
    public short PercentualeAvviso { get; set; }
}
