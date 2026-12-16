namespace Casa.Domain;

/// <summary>
/// Debito o credito verso terzi. È personale: la vede e la gestisce solo il membro che l'ha registrata
/// (<see cref="CreatoDaUtenteId"/>). È saldata quando ha il movimento collegato; data e modalità del
/// saldo sono quelle del movimento.
/// </summary>
public class VoceDareAvere : Entita, IDiAbitazione
{
    public const int LunghezzaControparte = 80;
    public const int LunghezzaDescrizione = 200;

    public int AbitazioneId { get; set; }
    public TipoVoceDareAvere Tipo { get; set; }

    /// <summary>Nome a testo libero di chi deve avere o dare.</summary>
    public string Controparte { get; set; } = "";

    /// <summary>Sempre positivo: il verso lo dà il tipo.</summary>
    public decimal Importo { get; set; }

    /// <summary>Data in cui è nato il debito o il credito.</summary>
    public DateOnly Data { get; set; }

    public string? Descrizione { get; set; }

    public int? MovimentoId { get; set; }
    public Movimento? Movimento { get; set; }

    /// <summary>Proprietario della voce.</summary>
    public int CreatoDaUtenteId { get; set; }
    public Utente CreatoDa { get; set; } = null!;

    /// <summary>
    /// Movimento di saldo pari alla somma delle voci, tutte dello stesso tipo, controparte e proprietario:
    /// uscita per i debiti, entrata per i crediti, registrato dal proprietario e senza fornitore.
    /// </summary>
    public static Movimento CreaMovimento(
        IReadOnlyCollection<VoceDareAvere> voci, DateOnly data, int modalitaPagamentoId, int categoriaId)
    {
        var prima = InOrdine(voci).First();
        return new Movimento
        {
            AbitazioneId = prima.AbitazioneId,
            Tipo = prima.Tipo == TipoVoceDareAvere.Debito ? TipoMovimento.Uscita : TipoMovimento.Entrata,
            Data = data,
            Importo = voci.Sum(v => v.Importo),
            CategoriaId = categoriaId,
            ModalitaPagamentoId = modalitaPagamentoId,
            CreatoDaUtenteId = prima.CreatoDaUtenteId,
            Descrizione = DescrizioneMovimento(voci),
        };
    }

    /// <summary>
    /// Riallinea il movimento di saldo alle voci rimaste: importo, descrizione e, con divisione Personale,
    /// la sua unica quota (da caricare prima). Pagatore e divisione non cambiano.
    /// </summary>
    public static void RiallineaMovimento(Movimento movimento, IReadOnlyCollection<VoceDareAvere> rimaste)
    {
        movimento.Importo = rimaste.Sum(v => v.Importo);
        movimento.Descrizione = DescrizioneMovimento(rimaste);
        if (movimento.Divisione == DivisioneSpesa.Personale)
        {
            movimento.Quote.Single().Importo = movimento.Importo;
        }
    }

    private static IOrderedEnumerable<VoceDareAvere> InOrdine(IEnumerable<VoceDareAvere> voci) =>
        voci.OrderBy(v => v.Data).ThenBy(v => v.Id);

    /// <summary>
    /// "Debito verso Paolo" o "Credito da Luca – Cena, Regalo" (la controparte è quella della voce
    /// più vecchia), entro la lunghezza del movimento.
    /// </summary>
    private static string DescrizioneMovimento(IReadOnlyCollection<VoceDareAvere> voci)
    {
        var ordinate = InOrdine(voci).ToList();
        var prima = ordinate[0];
        var testo = prima.Tipo == TipoVoceDareAvere.Debito
            ? $"Debito verso {prima.Controparte}"
            : $"Credito da {prima.Controparte}";
        var descrizioni = string.Join(", ", ordinate.Select(v => v.Descrizione).Where(d => !string.IsNullOrWhiteSpace(d)));
        if (descrizioni.Length > 0)
        {
            testo += $" – {descrizioni}";
        }
        return testo.Length <= Movimento.LunghezzaDescrizione ? testo : testo[..Movimento.LunghezzaDescrizione];
    }
}
