namespace Casa.Domain;

/// <summary>
/// Modello di un movimento che si ripete (affitto, abbonamenti, rate, stipendio) con la sua regola
/// di ripetizione. I movimenti dovuti si generano una volta sola, collegati alla ricorrenza tramite
/// <see cref="Movimento.MovimentoRicorrenteId"/> e <see cref="Movimento.DataOccorrenza"/>.
/// </summary>
public class MovimentoRicorrente : Entita, IDiAbitazione
{
    public const int LunghezzaNome = 80;
    public const int IntervalloMassimo = 52;
    public const int OccorrenzeMassime = 600;

    public int AbitazioneId { get; set; }
    public required string Nome { get; set; }

    // Dati del movimento, copiati in ogni movimento generato.
    public TipoMovimento Tipo { get; set; }
    public decimal Importo { get; set; }
    public int? CategoriaId { get; set; }
    public Categoria? Categoria { get; set; }
    public int ModalitaPagamentoId { get; set; }
    public ModalitaPagamento ModalitaPagamento { get; set; } = null!;
    public int? ModalitaDestinazioneId { get; set; }
    public ModalitaPagamento? ModalitaDestinazione { get; set; }
    public string? Descrizione { get; set; }

    // Regola di ripetizione.
    public FrequenzaRicorrenza Frequenza { get; set; }

    /// <summary>Ogni quante settimane, mesi o anni (1–52).</summary>
    public short Intervallo { get; set; } = 1;

    /// <summary>Prima occorrenza; il giorno fa da riferimento per le successive.</summary>
    public DateOnly DataInizio { get; set; }

    /// <summary>Ultimo giorno utile (incluso). Esclusiva con <see cref="NumeroOccorrenze"/>.</summary>
    public DateOnly? DataFine { get; set; }

    /// <summary>Numero di movimenti da generare (le rate). Le occorrenze saltate non contano.</summary>
    public short? NumeroOccorrenze { get; set; }

    public short OccorrenzeGenerate { get; set; }

    /// <summary>Indice (da <see cref="DataInizio"/>) della prossima occorrenza.</summary>
    public short IndiceProssima { get; set; }

    /// <summary>Cache dell'occorrenza <see cref="IndiceProssima"/>; null = ricorrenza conclusa.</summary>
    public DateOnly? ProssimaData { get; set; }

    /// <summary>False = sospesa (o disattivata perché eliminata dopo aver generato movimenti).</summary>
    public bool Attiva { get; set; } = true;

    /// <summary>Membro che ha creato la ricorrenza: è l'autore dei movimenti generati.</summary>
    public int CreatoDaUtenteId { get; set; }
    public Utente CreatoDa { get; set; } = null!;

    public bool Conclusa => ProssimaData is null;

    public DateOnly Occorrenza(int n) => CalendarioRicorrenza.Occorrenza(DataInizio, Frequenza, Intervallo, n);

    /// <summary>Ricalcola <see cref="ProssimaData"/> da indice e limiti (fine o numero di occorrenze).</summary>
    public void AggiornaProssima() => ProssimaData = DataDopo(IndiceProssima, OccorrenzeGenerate);

    /// <summary>Riparte dalla nuova data di inizio (regola cambiata): le occorrenze già generate restano.</summary>
    public void RipartiDaInizio()
    {
        IndiceProssima = 0;
        AggiornaProssima();
    }

    /// <summary>
    /// Crea il movimento della prossima occorrenza e avanza. Da chiamare solo se non è conclusa.
    /// </summary>
    public Movimento GeneraProssima()
    {
        var data = ProssimaData ?? throw new InvalidOperationException("La ricorrenza è conclusa.");
        var movimento = new Movimento
        {
            AbitazioneId = AbitazioneId,
            Tipo = Tipo,
            Data = data,
            Importo = Importo,
            CategoriaId = CategoriaId,
            ModalitaPagamentoId = ModalitaPagamentoId,
            ModalitaDestinazioneId = ModalitaDestinazioneId,
            Descrizione = Descrizione,
            CreatoDaUtenteId = CreatoDaUtenteId,
            MovimentoRicorrenteId = Id,
            DataOccorrenza = data,
        };

        OccorrenzeGenerate++;
        IndiceProssima++;
        AggiornaProssima();
        return movimento;
    }

    /// <summary>Salta la prossima occorrenza senza registrarla: non conta per <see cref="NumeroOccorrenze"/>.</summary>
    public void Salta()
    {
        if (Conclusa)
        {
            return;
        }
        IndiceProssima++;
        AggiornaProssima();
    }

    /// <summary>Salta le occorrenze anteriori a <paramref name="oggi"/> ("Riparti da oggi").</summary>
    public void SaltaFinoA(DateOnly oggi)
    {
        while (ProssimaData is { } prossima && prossima < oggi)
        {
            Salta();
        }
    }

    /// <summary>Le prossime date previste (al massimo <paramref name="quante"/>), rispettando i limiti.</summary>
    public List<DateOnly> ProssimeDate(int quante)
    {
        var date = new List<DateOnly>(quante);
        for (var i = 0; i < quante && DataDopo(IndiceProssima + i, OccorrenzeGenerate + i) is { } data; i++)
        {
            date.Add(data);
        }
        return date;
    }

    /// <summary>Occorrenze dovute fino a <paramref name="oggi"/> e non ancora registrate (al massimo <paramref name="massimo"/>).</summary>
    public int Arretrati(DateOnly oggi, int massimo = 400)
    {
        var conteggio = 0;
        while (conteggio < massimo
            && DataDopo(IndiceProssima + conteggio, OccorrenzeGenerate + conteggio) is { } data
            && data <= oggi)
        {
            conteggio++;
        }
        return conteggio;
    }

    private DateOnly? DataDopo(int indice, int generate)
    {
        if (NumeroOccorrenze is { } numero && generate >= numero)
        {
            return null;
        }
        var data = Occorrenza(indice);
        return DataFine is { } fine && data > fine ? null : data;
    }
}
