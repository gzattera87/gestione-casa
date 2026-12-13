## Why

La spesa della casa oggi si organizza fuori dall'app (foglietti, note sul telefono, messaggi tra i membri), con il risultato di articoli dimenticati o comprati due volte. Una lista della spesa condivisa tra i membri dell'abitazione, da spuntare mentre si compra e da stampare o inviare a chi va al negozio, porta nell'app un'attività quotidiana strettamente legata alle uscite della casa.

## What Changes

- Nuova sezione **Spesa** (nuova tab): l'abitazione può avere **più liste** con un nome (es. "Supermercato", "Ferramenta"), condivise tra tutti i membri: ogni membro può crearle, rinominarle ed eliminarle.
- Ogni lista contiene **articoli** con nome (obbligatorio), quantità opzionale a testo libero (es. "2 kg", "x3") e nota opzionale.
- Un articolo si può marcare **acquistato** (e riportare a "da acquistare"): resta in lista, barrato in fondo, con chi l'ha acquistato e quando. Un comando **"Rimuovi acquistati"** svuota la lista dagli articoli già presi.
- Non si può aggiungere due volte lo stesso articolo ancora da acquistare nella stessa lista (stesso nome, senza distinzione di maiuscole).
- **Stampa in PDF**: genera sul dispositivo un PDF della lista con gli articoli da acquistare, ognuno preceduto da una casella vuota da spuntare a penna; il PDF si scarica o si condivide con il foglio di condivisione del dispositivo.
- **Condividi su WhatsApp**: apre WhatsApp con un messaggio di testo già pronto (titolo della lista e articoli da acquistare con quantità e nota), da inviare al contatto o al gruppo scelto.
- **Offline in sola consultazione**: le liste già aperte restano visibili senza rete (con l'indicazione dei dati salvati) e si possono stampare e condividere; creare, modificare, spuntare ed eliminare richiedono la connessione.

## Capabilities

### New Capabilities
- `lista-spesa`: liste della spesa dell'abitazione condivise tra i membri, articoli con quantità e nota, stato acquistato e rimozione degli acquistati, stampa PDF con caselle da spuntare, condivisione del testo via WhatsApp, isolamento tra abitazioni.

### Modified Capabilities
- `offline`: nuovi requisiti per la consultazione offline delle liste della spesa (con stampa e condivisione) e per le loro modifiche, che richiedono la connessione.

## Impact

- **Database**: nuove tabelle `ListaSpesa` e `ArticoloSpesa`; migration EF Core `AddListaSpesa`.
- **Backend**: nuovo modulo `ListaSpesa` in `Casa.Api` (endpoint CRUD liste e articoli, spunta, rimozione acquistati), entità e configurazioni in `Casa.Domain` / `Casa.Infrastructure`.
- **API**: nuove rotte sotto `/api/v1/abitazioni/{abitazioneId}/liste-spesa`.
- **Frontend**: nuova tab "Spesa" (sesta), pagine elenco liste e dettaglio lista, modale articolo, generazione PDF e testo WhatsApp, cache offline tramite `CacheDatiService`.
- **Dipendenze**: nuova dipendenza frontend `jspdf`, caricata solo quando si stampa (import dinamico).
- Nessuna modifica incompatibile per i client esistenti.
