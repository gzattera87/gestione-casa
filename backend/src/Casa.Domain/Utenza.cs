namespace Casa.Domain;

/// <summary>Fornitura della casa (luce, gas, acqua, internet, TARI, condominio...).</summary>
public class Utenza : Entita, IDiAbitazione
{
    public const int LunghezzaNome = 60;
    public const int LunghezzaCodiceFornitura = 40;

    public int AbitazioneId { get; set; }
    public required string Nome { get; set; }
    public TipoUtenza Tipo { get; set; }
    public int? FornitoreId { get; set; }
    public Fornitore? Fornitore { get; set; }

    /// <summary>POD, PDR, matricola: attributo descrittivo, non chiave.</summary>
    public string? CodiceFornitura { get; set; }

    public int? CategoriaUtenzaId { get; set; }
    public CategoriaUtenza? CategoriaUtenza { get; set; }

    public UnitaMisura UnitaMisura { get; set; }

    /// <summary>Modalità abituale, proposta quando si paga una bolletta (opzionale).</summary>
    public int? ModalitaPagamentoId { get; set; }
    public ModalitaPagamento? ModalitaPagamento { get; set; }

    /// <summary>
    /// Addebito automatico (RID/SDD): le bollette generate da una ricorrenza collegata
    /// sono registrate già pagate.
    /// </summary>
    public bool PagamentoAutomatico { get; set; }

    public bool Attiva { get; set; } = true;

    /// <summary>Unità proposta per un tipo: kWh per la luce, Smc per il gas, m³ per l'acqua, nessuna altrimenti.</summary>
    public static UnitaMisura UnitaPredefinita(TipoUtenza tipo) => tipo switch
    {
        TipoUtenza.Luce => UnitaMisura.kWh,
        TipoUtenza.Gas => UnitaMisura.Smc,
        TipoUtenza.Acqua => UnitaMisura.MetriCubi,
        _ => UnitaMisura.Nessuna,
    };
}
