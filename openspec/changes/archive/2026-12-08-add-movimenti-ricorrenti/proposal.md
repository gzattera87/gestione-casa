# Proposal

## Why

Una parte importante delle spese della casa si ripete sempre uguale: affitto o mutuo,
abbonamenti (streaming, palestra, assicurazione), rate di un acquisto. Oggi vanno
registrate a mano ogni volta, e quando ci si dimentica i totali mensili e la dashboard
sono sbagliati. Serve poter descrivere una volta sola "affitto 750 € il 5 di ogni mese
dal conto corrente" e lasciare che l'app registri i movimenti alla scadenza.

## What Changes

- Nuova anagrafica **movimento ricorrente** per abitazione: modello di movimento
  (tipo, importo, categoria, modalità, destinazione per i giroconti, descrizione) con
  una regola di ripetizione: frequenza (Settimanale, Mensile, Annuale) e intervallo
  ("ogni 2 mesi", "ogni 3 mesi"), data di inizio e fine opzionale per data o per numero
  di occorrenze (le rate).
- **Generazione automatica e idempotente** dei movimenti dovuti fino a oggi: l'app la
  richiede all'apertura dell'abitazione, la stessa occorrenza non viene mai registrata
  due volte, anche se due membri aprono l'app insieme. I movimenti generati sono
  movimenti normali (modificabili ed eliminabili) collegati alla ricorrenza.
- Fine del mese gestita: una ricorrenza del 31 cade il 30 o il 28/29 nei mesi più corti,
  e torna al 31 quando il mese lo consente.
- **Salta la prossima occorrenza** (es. un mese di abbonamento sospeso) e
  **sospendi/riattiva** la ricorrenza.
- Modificare una ricorrenza cambia solo le occorrenze future; i movimenti già generati
  restano come sono.
- Nuova pagina Impostazioni → "Movimenti ricorrenti" con prossime date previste; nella
  scheda Movimenti un'icona segnala i movimenti generati da una ricorrenza.

## Capabilities

### New Capabilities
- `movimenti-ricorrenti`: definizione delle ricorrenze, calcolo delle date,
  generazione idempotente dei movimenti dovuti, salto e sospensione.

### Modified Capabilities
- `movimenti`: un movimento può essere generato da una ricorrenza e ne mostra il
  collegamento (requisito aggiunto, nessun requisito esistente cambia).

## Impact

- **Backend**: nuova entità `MovimentoRicorrente` con enum `FrequenzaRicorrenza`;
  `Movimento` riceve `MovimentoRicorrenteId` e `DataOccorrenza`; calcolo delle date in
  `Casa.Domain` (funzione pura); nuovo modulo `Casa.Api/Ricorrenze/`; `IUsoAnagrafiche`
  considera le ricorrenze come uso di categorie e modalità; migration EF Core.
- **Frontend**: pagina e modale ricorrenze in `anagrafiche/`, chiamata di generazione
  all'apertura della scheda Movimenti, icona nei movimenti generati, modelli in
  `core/modelli.ts`.
- **Test**: xUnit + Testcontainers (generazione, idempotenza, concorrenza, isolamento),
  test unitari del calendario, Vitest per pagina e modale.
- **API**: solo aggiunte. Nessuna nuova dipendenza.
- Nessuno scheduler lato server: la generazione avviene alla prima apertura utile.
  `add-promemoria-scadenze` introdurrà un job giornaliero che potrà richiamare lo stesso
  servizio.
