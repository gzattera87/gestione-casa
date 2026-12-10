# Proposal

## Why

Le spese si registrano spesso nel momento in cui si fanno: al supermercato in
seminterrato, in metropolitana, in montagna o nella casa al mare con poca copertura. Oggi
senza rete il salvataggio fallisce e la spesa va ricordata e reinserita dopo, quindi spesso
si perde. L'app è già una PWA installabile: deve permettere di registrare i movimenti anche
offline e inviarli da sola appena torna la connessione.

## What Changes

- **Avvio e consultazione offline**: l'app si apre senza rete (sessione e sblocco
  biometrico sono già locali) e mostra gli ultimi dati scaricati di movimenti, bollette e
  anagrafiche dell'abitazione corrente, con l'indicazione "Offline · dati del 08/12 alle
  10:37".
- **Nuovi movimenti offline**: entrate, uscite e giroconti si registrano senza rete con le
  categorie e modalità scaricate; finiscono in una **coda locale** sul dispositivo e
  compaiono in cima all'elenco come "Da sincronizzare".
- **Sincronizzazione automatica** in ordine di inserimento al ritorno della rete,
  all'apertura dell'app e con "Sincronizza ora"; con nuovi tentativi in caso di errore di
  rete o del server.
- **Nessun doppione**: ogni movimento creato offline ha una chiave generata sul dispositivo;
  il server la usa per riconoscere un invio ripetuto (es. risposta persa) e non registrarlo
  due volte.
- **Errori gestiti**: se il server rifiuta un movimento (categoria disattivata nel
  frattempo, utente non più membro) resta in coda come "Da correggere": si può modificare e
  rinviare, oppure scartare.
- Finché sono in coda, i movimenti si possono modificare o eliminare sul dispositivo.
- Il logout con movimenti non sincronizzati chiede conferma, perché andrebbero persi.
- Fuori ambito: modifiche e cancellazioni offline di movimenti già sincronizzati, bollette
  e anagrafiche offline (le relative azioni mostrano "Serve la connessione").

## Capabilities

### New Capabilities
- `offline`: cache locale dei dati consultati, coda dei movimenti creati offline,
  sincronizzazione, gestione degli errori e indicatori di stato.

### Modified Capabilities
- `movimenti`: la creazione di un movimento accetta una chiave del client e diventa
  idempotente rispetto a quella chiave (requisito aggiunto, nessuno modificato).

## Impact

- **Backend**: colonna `Movimento.ChiaveClient` (uuid, UNIQUE per abitazione:
  identificativo esterno, non chiave) e migration EF Core; `POST /movimenti` idempotente.
  Nessun nuovo endpoint.
- **Frontend**: archivio locale IndexedDB (wrapper minimo senza nuove dipendenze), servizio
  di connettività, cache dei dati per abitazione, coda e sincronizzatore, adattamento di
  `MovimentiPage` e `MovimentoModaleComponent`, indicatori nell'intestazione, conferma al
  logout. Il `dataGroup` del service worker Angular sulle API viene rimosso: la cache dei
  dati diventa esplicita e controllata dall'app.
- **Test**: xUnit + Testcontainers per l'idempotenza; Vitest per coda, sincronizzatore e
  cache (con `fake-indexeddb` solo come devDependency di test, se non è sufficiente jsdom);
  Playwright con `context.setOffline(true)`.
- Da sviluppare per ultima: tocca il flusso di salvataggio dei movimenti, che le change
  precedenti arricchiscono (ricorrenze, ripartizione, avvisi soglia).
