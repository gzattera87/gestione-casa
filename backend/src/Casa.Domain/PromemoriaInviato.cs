namespace Casa.Domain;

/// <summary>
/// Registro dei promemoria già inviati: al più uno per (bolletta, utente, tipo), così
/// un'esecuzione ripetuta non manda doppioni. Riga tecnica scritta dal job giornaliero,
/// che lavora su tutte le abitazioni: per questo non è <see cref="IDiAbitazione"/>, ma
/// ogni lettura filtra comunque per <see cref="AbitazioneId"/>.
/// </summary>
public class PromemoriaInviato : Entita
{
    public int AbitazioneId { get; set; }

    public int BollettaId { get; set; }
    public Bolletta Bolletta { get; set; } = null!;

    public int UtenteId { get; set; }

    public TipoPromemoria Tipo { get; set; }

    public DateTimeOffset InviatoIl { get; set; }
}
