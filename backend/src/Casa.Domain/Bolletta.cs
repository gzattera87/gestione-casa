namespace Casa.Domain;

/// <summary>
/// Bolletta di un'utenza. <see cref="Importo"/> può essere negativo (conguaglio a credito):
/// eccezione consapevole alla regola degli importi positivi, che vale per i movimenti.
/// Quando è pagata ha la data di pagamento e il movimento collegato, altrimenti nessuno dei due.
/// </summary>
public class Bolletta : Entita, IDiAbitazione
{
    public const int LunghezzaNumeroDocumento = 40;
    public const int LunghezzaNote = 500;

    /// <summary>Una bolletta non pagata è "in scadenza" se scade entro questi giorni.</summary>
    public const int GiorniPreavvisoScadenza = 7;

    public int AbitazioneId { get; set; }

    public int UtenzaId { get; set; }
    public Utenza Utenza { get; set; } = null!;

    public string? NumeroDocumento { get; set; }
    public DateOnly? DataEmissione { get; set; }
    public DateOnly PeriodoDal { get; set; }
    public DateOnly PeriodoAl { get; set; }
    public decimal? Consumo { get; set; }
    public decimal Importo { get; set; }

    /// <summary>Conguaglio, a debito o a credito: sempre vero con importo negativo.</summary>
    public bool Conguaglio { get; private set; }

    /// <summary>
    /// Parte di <see cref="Importo"/> dovuta al conguaglio, con segno; null = l'intera bolletta.
    /// </summary>
    public decimal? QuotaConguaglio { get; private set; }
    public DateOnly DataScadenza { get; set; }
    public DateOnly? DataPagamento { get; set; }

    public int? MovimentoId { get; set; }
    public Movimento? Movimento { get; set; }

    public int CreatoDaUtenteId { get; set; }
    public Utente CreatoDa { get; set; } = null!;

    public string? Note { get; set; }

    /// <summary>Ricorrenza che ha generato la bolletta (null per le bollette inserite a mano).</summary>
    public int? MovimentoRicorrenteId { get; set; }
    public MovimentoRicorrente? MovimentoRicorrente { get; set; }

    /// <summary>
    /// Data dell'occorrenza generata: con <see cref="MovimentoRicorrenteId"/> garantisce che
    /// l'occorrenza sia registrata una volta sola.
    /// </summary>
    public DateOnly? DataOccorrenza { get; set; }

    public bool ACredito => Importo < 0;

    /// <summary>
    /// Da chiamare dopo aver impostato <see cref="Importo"/>: con importo negativo la bolletta è
    /// comunque un conguaglio; senza conguaglio la quota non si conserva.
    /// </summary>
    public void ImpostaConguaglio(bool conguaglio, decimal? quota = null)
    {
        Conguaglio = conguaglio || ACredito;
        QuotaConguaglio = Conguaglio ? quota : null;
    }

    /// <summary>Verso del movimento di pagamento: entrata per un conguaglio a credito, altrimenti uscita.</summary>
    public TipoMovimento TipoMovimentoPagamento => ACredito ? TipoMovimento.Entrata : TipoMovimento.Uscita;

    /// <summary>
    /// Importo del movimento di pagamento: una quota di conguaglio positiva e minore dell'importo
    /// si sottrae; in ogni altro caso vale l'importo assoluto.
    /// </summary>
    public decimal ImportoMovimento =>
        QuotaConguaglio is { } quota && quota > 0 && quota < Importo ? Importo - quota : Math.Abs(Importo);

    /// <summary>
    /// Importo, verso, categoria, fornitore e descrizione del movimento di pagamento derivano dalla bolletta;
    /// data e modalità no. <paramref name="categoriaId"/> è la categoria di sistema del verso.
    /// </summary>
    public void AllineaMovimento(Movimento movimento, string nomeUtenza, int categoriaId, int? fornitoreId)
    {
        movimento.Tipo = TipoMovimentoPagamento;
        movimento.CategoriaId = categoriaId;
        movimento.ModalitaDestinazioneId = null;
        movimento.FornitoreId = fornitoreId;
        movimento.Importo = ImportoMovimento;
        movimento.Descrizione = DescrizioneMovimento(nomeUtenza, PeriodoDal, PeriodoAl);
    }

    /// <summary>"Bolletta Luce casa 01/11/2026–31/12/2026".</summary>
    public static string DescrizioneMovimento(string nomeUtenza, DateOnly dal, DateOnly al) =>
        string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"Bolletta {nomeUtenza} {dal:dd/MM/yyyy}–{al:dd/MM/yyyy}");

    public StatoBolletta Stato(DateOnly oggi) => CalcolaStato(DataScadenza, DataPagamento, oggi);

    public decimal? CostoUnitario => CalcolaCostoUnitario(Importo, Consumo);

    public static StatoBolletta CalcolaStato(DateOnly dataScadenza, DateOnly? dataPagamento, DateOnly oggi)
    {
        if (dataPagamento is not null)
        {
            return StatoBolletta.Pagata;
        }
        if (dataScadenza < oggi)
        {
            return StatoBolletta.Scaduta;
        }
        return dataScadenza <= oggi.AddDays(GiorniPreavvisoScadenza) ? StatoBolletta.InScadenza : StatoBolletta.DaPagare;
    }

    /// <summary>Importo / consumo con 4 decimali; null senza consumo (es. internet) o con consumo zero.</summary>
    public static decimal? CalcolaCostoUnitario(decimal importo, decimal? consumo) =>
        consumo is > 0 ? Math.Round(importo / consumo.Value, 4, MidpointRounding.AwayFromZero) : null;
}
