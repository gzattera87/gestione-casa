## Why

Oggi il saldo è calcolato per singola modalità di pagamento: una carta di debito, il
bonifico e l'addebito diretto che pescano dallo stesso conto corrente hanno saldi separati,
e solo una Carta può dire su quale "Conto" (che è a sua volta una modalità) viene addebitata.
Nella realtà il saldo appartiene al conto corrente, che può essere personale o cointestato:
serve un'anagrafica dei conti a cui collegare le modalità, così che i movimenti fatti con
mezzi diversi incidano sul saldo dello stesso conto.

## What Changes

- Nuova anagrafica **Conto** dell'abitazione: nome, istituto opzionale, intestatari (zero,
  uno o più membri: nessuno = conto comune della casa, uno = personale, più di uno =
  cointestato), saldo iniziale con data, icona, ordine, attivo/disattivato. CRUD sotto
  `/api/v1/abitazioni/{abitazioneId}/conti` e pagina Impostazioni → Conti.
- Ogni modalità di pagamento, di qualunque tipo, può essere collegata facoltativamente a un
  conto (`ContoId`). **BREAKING**: sostituisce il collegamento Carta → modalità di tipo
  Conto (`ContoAddebitoId`).
- **BREAKING**: il saldo diventa dei conti. Saldo iniziale e data del saldo iniziale si
  spostano dalla modalità al conto; il saldo corrente di un conto somma i movimenti di tutte
  le modalità collegate. Le modalità non collegate a un conto non hanno saldo.
  `GET /modalita-pagamento/saldi` è sostituito da `GET /conti/saldi`.
- Migrazione automatica: ogni modalità di tipo Conto esistente genera un Conto con stesso
  nome, titolare come intestatario, saldo iniziale e data; la modalità e le carte che vi
  erano addebitate vengono collegate al nuovo conto. Nessun movimento cambia.
- Dati iniziali di una nuova abitazione: oltre alle modalità "Conto corrente" e "Contanti"
  viene creato il conto comune "Conto corrente", a cui è collegata l'omonima modalità.
- Ripartizione spese: se la modalità non ha titolare, il pagatore proposto è l'unico
  intestatario del conto collegato, se è un membro attuale.
- Creazione in linea di un conto dal campo Conto della modale della modalità di pagamento.
- Conti consultabili offline (dati in cache con data di aggiornamento); creazione e modifica richiedono la rete.

## Capabilities

### New Capabilities
- `conti`: anagrafica dei conti dell'abitazione con intestatari, collegamento delle modalità
  di pagamento e calcolo del saldo corrente per conto.

### Modified Capabilities
- `modalita-pagamento`: la modalità perde saldo iniziale e saldo corrente; il collegamento
  Carta → Conto diventa collegamento facoltativo di qualunque modalità a un Conto; le
  modalità iniziali includono il collegamento al conto iniziale.
- `ripartizione-spese`: il pagatore proposto considera anche l'intestatario unico del conto
  collegato alla modalità.
- `lookup-anagrafiche`: la creazione in linea copre anche il campo Conto della modalità.
- `offline`: i conti sono disponibili in sola lettura offline; le modifiche richiedono la connessione.

## Impact

- **Database**: nuove tabelle `Conto` e `IntestatarioConto`; su `ModalitaPagamento` nuova
  colonna `ContoId`, rimozione di `ContoAddebitoId`, `SaldoIniziale`, `DataSaldoIniziale`.
  Migration EF Core con conversione dei dati esistenti in SQL.
- **API**: nuovi endpoint `/conti` (CRUD, ordine, saldi); `ModalitaPagamentoDto` e
  `ModalitaPagamentoRichiesta` cambiano (via `contoAddebitoId`, `saldoIniziale`,
  `dataSaldoIniziale`; nuovi `contoId`, `contoNome`); rimosso `GET /modalita-pagamento/saldi`.
- **Backend**: `ModalitaPagamento`, configurazioni EF, `SaldiEndpoints`,
  `DatiInizialiAnagrafiche`, `IUsoAnagrafiche`, `RipartizioneMovimenti` (pagatore proposto),
  test xUnit relativi.
- **Frontend**: nuova pagina e modale Conti, servizio `conti.service`, voce in Impostazioni;
  `modalita-pagamento.page` e `modalita-modale` senza saldi e con campo Conto; `modelli.ts`.
- **Offline**: `add-offline` è archiviata e non copre i conti; la lettura offline dell'anagrafica Conti (elenco e saldi in cache, scritture solo online) è gestita da questa change.
