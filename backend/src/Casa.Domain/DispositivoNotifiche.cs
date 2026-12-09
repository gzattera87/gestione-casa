namespace Casa.Domain;

/// <summary>
/// Dispositivo di un utente registrato per le notifiche push. È dell'utente, non di
/// un'abitazione: riceve i promemoria di tutte le abitazioni di cui l'utente è membro.
/// </summary>
public class DispositivoNotifiche : Entita
{
    public const int LunghezzaToken = 512;
    public const int LunghezzaDescrizione = 120;

    /// <summary>Un dispositivo non più rinnovato da questi giorni viene eliminato.</summary>
    public const int GiorniInattivitaMassima = 270;

    public int UtenteId { get; set; }
    public Utente Utente { get; set; } = null!;

    /// <summary>Token di registrazione FCM: identificativo esterno, univoco ma mai usato come chiave.</summary>
    public required string Token { get; set; }

    public PiattaformaPush Piattaforma { get; set; }

    /// <summary>Descrizione leggibile, es. "Chrome su Android".</summary>
    public string? Descrizione { get; set; }

    /// <summary>Ultima registrazione del token da parte dell'app.</summary>
    public DateTimeOffset UltimoUsoIl { get; set; }
}
