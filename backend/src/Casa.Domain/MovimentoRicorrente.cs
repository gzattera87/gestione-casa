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
    public int? FornitoreId { get; set; }
    public Fornitore? Fornitore { get; set; }
    public string? Descrizione { get; set; }

    /// <summary>
    /// Utenza collegata (solo uscite, senza categoria né fornitore): ogni occorrenza registra una
    /// bolletta dell'utenza invece di un movimento semplice.
    /// </summary>
    public int? UtenzaId { get; set; }
    public Utenza? Utenza { get; set; }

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
            FornitoreId = FornitoreId,
            Descrizione = Descrizione,
            CreatoDaUtenteId = CreatoDaUtenteId,
            MovimentoRicorrenteId = Id,
            DataOccorrenza = data,
        };

        Avanza();
        return movimento;
    }

    /// <summary>
    /// Crea la bolletta della prossima occorrenza per l'utenza collegata e avanza come
    /// <see cref="GeneraProssima"/> (la bolletta conta come occorrenza generata). Il periodo va dalla
    /// data dell'occorrenza al giorno prima della successiva prevista dalla regola, limitato alla data
    /// di fine. Con il pagamento automatico dell'utenza la bolletta è già pagata, con il movimento
    /// collegato (<paramref name="categoriaUtenzeId"/> = categoria di sistema delle uscite delle bollette).
    /// Da chiamare solo se non è conclusa.
    /// </summary>
    public Bolletta GeneraBollettaProssima(Utenza utenza, int categoriaUtenzeId)
    {
        var data = ProssimaData ?? throw new InvalidOperationException("La ricorrenza è conclusa.");
        if (UtenzaId != utenza.Id)
        {
            throw new InvalidOperationException("L'utenza non è quella collegata alla ricorrenza.");
        }

        var bolletta = new Bolletta
        {
            AbitazioneId = AbitazioneId,
            UtenzaId = utenza.Id,
            PeriodoDal = data,
            PeriodoAl = FinePeriodo(IndiceProssima),
            Importo = Importo,
            DataScadenza = data,
            CreatoDaUtenteId = CreatoDaUtenteId,
            MovimentoRicorrenteId = Id,
            DataOccorrenza = data,
        };
        bolletta.ImpostaConguaglio(false);

        if (utenza.PagamentoAutomatico)
        {
            var movimento = new Movimento
            {
                AbitazioneId = AbitazioneId,
                Data = data,
                ModalitaPagamentoId = ModalitaPagamentoId,
                CreatoDaUtenteId = CreatoDaUtenteId,
                MovimentoRicorrenteId = Id,
                DataOccorrenza = data,
            };
            bolletta.AllineaMovimento(movimento, utenza.Nome, categoriaUtenzeId, utenza.FornitoreId);
            bolletta.Movimento = movimento;
            bolletta.DataPagamento = data;
        }

        Avanza();
        return bolletta;
    }

    /// <summary>
    /// Ultimo giorno del periodo dell'occorrenza <paramref name="indice"/>: il giorno prima della successiva
    /// secondo la regola pura (senza limiti, così anche l'ultima rata copre il suo periodo), non oltre la fine.
    /// </summary>
    public DateOnly FinePeriodo(int indice)
    {
        var fine = Occorrenza(indice + 1).AddDays(-1);
        return DataFine is { } limite && limite < fine ? limite : fine;
    }

    private void Avanza()
    {
        OccorrenzeGenerate++;
        IndiceProssima++;
        AggiornaProssima();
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
