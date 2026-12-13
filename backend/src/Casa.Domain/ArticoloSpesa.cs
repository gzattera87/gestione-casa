namespace Casa.Domain;

/// <summary>
/// Articolo di una lista della spesa. È da acquistare finché non ha <see cref="AcquistatoIl"/>;
/// data e autore dell'acquisto sono sempre valorizzati insieme.
/// </summary>
public class ArticoloSpesa : Entita, IDiAbitazione
{
    public const int LunghezzaNome = 80;
    public const int LunghezzaQuantita = 30;
    public const int LunghezzaNota = 200;

    public int AbitazioneId { get; set; }
    public int ListaSpesaId { get; set; }

    public required string Nome { get; set; }

    /// <summary>Testo libero (es. "2 kg", "x3"): non entra in nessun calcolo.</summary>
    public string? Quantita { get; set; }

    public string? Nota { get; set; }

    public DateTimeOffset? AcquistatoIl { get; private set; }
    public int? AcquistatoDaUtenteId { get; private set; }
    public Utente? AcquistatoDa { get; private set; }

    public int CreatoDaUtenteId { get; set; }
    public Utente CreatoDa { get; set; } = null!;

    public bool Acquistato => AcquistatoIl is not null;

    /// <summary>Su un articolo già acquistato non cambia nulla: restano autore e data della prima spunta.</summary>
    public void SegnaAcquistato(int utenteId, DateTimeOffset adesso)
    {
        if (Acquistato)
        {
            return;
        }

        AcquistatoIl = adesso;
        AcquistatoDaUtenteId = utenteId;
    }

    public void SegnaDaAcquistare()
    {
        AcquistatoIl = null;
        AcquistatoDaUtenteId = null;
        AcquistatoDa = null;
    }
}
