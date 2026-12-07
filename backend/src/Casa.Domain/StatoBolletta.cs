namespace Casa.Domain;

/// <summary>Stato di una bolletta: calcolato da data di pagamento e scadenza, mai salvato.</summary>
public enum StatoBolletta : short
{
    DaPagare = 1,
    InScadenza = 2,
    Scaduta = 3,
    Pagata = 4,
}
