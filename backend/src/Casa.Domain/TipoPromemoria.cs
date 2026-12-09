namespace Casa.Domain;

/// <summary>Momento del promemoria di una bolletta rispetto alla sua scadenza.</summary>
public enum TipoPromemoria : short
{
    /// <summary>Mancano al più i giorni di preavviso scelti dal membro.</summary>
    Preavviso = 1,

    /// <summary>La bolletta scade oggi.</summary>
    Scadenza = 2,

    /// <summary>La bolletta è scaduta e non pagata (inviato una volta, entro 7 giorni).</summary>
    Scaduta = 3,
}
