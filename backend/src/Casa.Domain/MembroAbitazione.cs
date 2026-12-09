namespace Casa.Domain;

/// <summary>Appartenenza di un utente a un'abitazione, con il suo ruolo e le sue preferenze di notifica.</summary>
public class MembroAbitazione : Entita
{
    public const short GiorniPreavvisoPredefiniti = 3;

    /// <summary>Giorni di preavviso ammessi per i promemoria delle bollette.</summary>
    public static readonly IReadOnlyList<short> GiorniPreavvisoAmmessi = [1, 3, 7];

    public int AbitazioneId { get; set; }
    public Abitazione Abitazione { get; set; } = null!;

    public int UtenteId { get; set; }
    public Utente Utente { get; set; } = null!;

    public RuoloAbitazione Ruolo { get; set; }

    /// <summary>Il membro riceve i promemoria delle bollette di questa abitazione.</summary>
    public bool PromemoriaBollette { get; set; } = true;

    /// <summary>Giorni prima della scadenza in cui arriva il preavviso (1, 3 o 7).</summary>
    public short GiorniPreavvisoBollette { get; set; } = GiorniPreavvisoPredefiniti;
}
