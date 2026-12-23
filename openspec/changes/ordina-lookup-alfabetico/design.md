# Design

## Context

Tutti i campi di scelta di un'anagrafica sono `ion-select` con la direttiva `appLookupRicerca` (26 usi). La direttiva, all'apertura, legge le `ion-select-option` presenti e le passa a `SceltaModaleComponent`, che le filtra con `contieneTesto` e mette «+ Nuovo…» (valore `NUOVO = -1`) in fondo. Il menu nativo di Ionic non viene mai mostrato: l'ordine che l'utente vede è quello delle voci nella modale.

L'ordine attuale arriva dal server e dai template:
- Fornitori e categorie utenza: per nome (`ToLower()`), ripetuto nei servizi con `localeCompare('it', base)`.
- Categorie, modalità, conti: per `Ordine` (poi nome).
- Utenze: attive prima.
- Le voci create in linea si aggiungono con `conAggiunte`, che riordina per nome.

Le voci speciali hanno valori che non sono id: `null` («Nessuna», «Nessuno», «Tutte», «Tutti», «Tutte le utenze») e la stringa `'tutte'` nel filtro della dashboard. Gli id delle anagrafiche sono interi positivi.

Nessuna tabella, colonna o endpoint cambia: il campo `Ordine` di Categoria, ModalitaPagamento e Conto resta com'è e continua a guidare pagine delle anagrafiche e saldi.

## Goals / Non-Goals

**Goals:**
- Un unico punto di ordinamento, valido per tutti i lookup presenti e futuri che usano `appLookupRicerca`.
- Confronto coerente con la ricerca (maiuscole e accenti ignorati).

**Non-Goals:**
- Cambiare l'ordine restituito dalle API o quello delle pagine di elenco.
- Ordinare `ion-select` senza `appLookupRicerca` (valori fissi, membri, abitazione).

## Decisions

### Ordinare nella modale di scelta, non nei template né nel backend
`SceltaModaleComponent` ordina le voci ricevute prima di filtrarle (`trovate` lavora su un `computed` già ordinato). Così l'ordinamento vale per tutti i 26 campi senza toccare template, servizi o endpoint, e funziona offline sulle voci in cache.

Alternative scartate:
- *Ordinare negli endpoint*: cambierebbe anche le pagine delle anagrafiche e i saldi, che per spec seguono l'ordine manuale; servirebbero endpoint o parametri separati.
- *Ordinare in ogni componente/template*: 26 punti da mantenere, facile dimenticarne uno nei lookup futuri.

### Voci speciali riconosciute dal valore
Una voce è «di anagrafica» se il suo valore è un intero positivo; tutte le altre (`null`, `'tutte'`, …) sono speciali e restano in cima nell'ordine del template. `NUOVO` è già escluso da `trovate` e mostrato in fondo. Si evita così un nuovo attributo da aggiungere ai template.

Alternativa scartata: marcare le voci fisse con un attributo (es. `data-fissa`) letto dalla direttiva — più esplicito ma richiede di modificare ogni template e ricordarsene nei nuovi.

### Confronto con `Intl.Collator('it', { sensitivity: 'base', numeric: true })`
Coerente con `contieneTesto` (maiuscole e accenti ignorati) e con i `localeCompare` già usati nei servizi; `numeric` ordina "Conto 2" prima di "Conto 10". Il collator si crea una volta a livello di modulo. A parità di testo si mantiene l'ordine originale (`Array.prototype.sort` è stabile).

Si ordina per il testo mostrato (`VoceScelta.testo`), quindi i suffissi come "(disattivato)" o "(E)/(U)" restano dopo il nome e non alterano l'ordine principale.

### `conAggiunte` invariata
Ordina già per nome; con la modale che riordina comunque, il suo ordine non è più visibile. Non serve toccarla.

## Risks / Trade-offs

- [Un futuro lookup usa come valore di anagrafica qualcosa che non è un intero positivo] → sarebbe trattato come voce speciale e non ordinato; documentato nel commento della modale e coperto da un test.
- [L'ordine manuale di categorie/modalità perde effetto nei moduli, dove l'utente potrebbe averlo impostato apposta] → scelta esplicita della richiesta; l'ordine resta nelle pagine delle anagrafiche.
- [Nel filtro Categoria dei movimenti entrate e uscite si mescolano] → accettato; il suffisso (E)/(U) le distingue.
