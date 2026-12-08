# Proposal

## Why

Oggi i movimenti dicono *cosa* (categoria) e *con cosa* (modalità) si è speso, ma non *dove*:
non si può sapere quanto si spende in un supermercato o da un certo fornitore, e il fornitore
delle utenze è solo un testo libero. Inoltre molte utenze hanno importi fissi e periodici
(internet, telefono, rate TARI, condominio) che oggi vanno registrate due volte: una ricorrenza
per il movimento e una bolletta a mano, oppure si rinuncia alla bolletta e quelle spese spariscono
dalle statistiche delle utenze.

## What Changes

- Nuova anagrafica **Fornitori** (esercenti e fornitori di servizi: supermercati, negozi,
  gestori di luce/gas/internet...) per abitazione, con nome univoco, note opzionali e
  disattivazione invece di cancellazione quando è usata. Pagina "Fornitori" in Impostazioni.
- **Categoria**: nuovo fornitore abituale opzionale, accanto alla modalità abituale.
- **Movimento**: nuovo fornitore opzionale per entrate e uscite (non per i giroconti). Nel modulo
  di nuovo movimento la scelta della categoria propone il suo fornitore abituale, salvo scelta
  manuale; l'elenco mostra il fornitore e si può filtrare per fornitore.
- **Movimento ricorrente**: fornitore opzionale, copiato nei movimenti generati.
- **Utenza**: il fornitore diventa un riferimento all'anagrafica (**BREAKING** per l'API:
  `fornitore` testo → `fornitoreId`/`fornitoreNome`); la migrazione crea i fornitori dai testi
  esistenti. Nuovo flag **pagamento automatico** (addebito diretto/RID).
- **Bolletta**: il movimento del pagamento riporta il fornitore dell'utenza.
- **Ricorrenza collegata a un'utenza**: una ricorrenza di uscita può essere collegata a un'utenza
  attiva. A ogni occorrenza dovuta, invece di un movimento semplice, il sistema registra una
  **bolletta** per quell'utenza (importo della ricorrenza, scadenza = data dell'occorrenza,
  periodo fino all'occorrenza successiva). Se l'utenza ha il pagamento automatico, la bolletta è
  registrata **già pagata** con il movimento collegato (modalità della ricorrenza); altrimenti
  resta **Da pagare**. La generazione resta idempotente e parte anche all'apertura della scheda
  Bollette.

## Capabilities

### New Capabilities
- `fornitori`: anagrafica dei fornitori/esercenti dell'abitazione (gestione, unicità del nome,
  disattivazione se usati, isolamento tra abitazioni, pagina nell'app).

### Modified Capabilities
- `categorie`: fornitore abituale opzionale della categoria.
- `movimenti`: fornitore opzionale nel movimento, proposta dal fornitore abituale della
  categoria, visualizzazione e filtro per fornitore, isolamento dei riferimenti.
- `movimenti-ricorrenti`: fornitore opzionale; collegamento opzionale a un'utenza con generazione
  di bollette (pagate se l'utenza ha pagamento automatico) al posto dei movimenti semplici.
- `utenze`: fornitore come riferimento all'anagrafica; flag pagamento automatico.
- `bollette`: bollette generate da una ricorrenza (riferimento alla ricorrenza, idempotenza,
  eliminazione) e fornitore dell'utenza sul movimento di pagamento.

## Impact

- **Database**: nuova tabella `Fornitore`; colonne `FornitoreId` su `Categoria`, `Movimento`,
  `MovimentoRicorrente`, `Utenza` (FK composite con `AbitazioneId`); `Utenza.PagamentoAutomatico`;
  `MovimentoRicorrente.UtenzaId`; `Bolletta.MovimentoRicorrenteId` + `DataOccorrenza` con indice
  UNIQUE; rimozione di `Utenza.Fornitore` (testo) dopo la migrazione dei dati.
- **API**: nuove rotte `/api/v1/abitazioni/{abitazioneId}/fornitori`; DTO e richieste di
  categorie, movimenti, ricorrenze, utenze, bollette estesi; filtro `fornitoreId` sui movimenti;
  esito della generazione ricorrenze con il numero di bollette registrate.
- **Backend**: `GeneratoreRicorrenze`, `IUsoAnagrafiche`, `BolletteEndpoints` (pagamento),
  `DatiMovimento`, validator FluentValidation; nuovi test xUnit + Testcontainers.
- **Frontend**: pagina e servizio Fornitori (con cache offline come le altre anagrafiche), modali
  di categoria, movimento, ricorrenza e utenza, filtri movimenti, elenco bollette (indicazione
  "Da ricorrenza"), coda offline dei movimenti con `fornitoreId`.
- Change in corso non toccate: `add-import-csv` potrà in seguito mappare il fornitore.
