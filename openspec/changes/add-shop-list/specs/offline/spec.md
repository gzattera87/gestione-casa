## ADDED Requirements

### Requirement: Liste della spesa disponibili offline
L'app SHALL salvare sul dispositivo l'elenco delle liste della spesa e il contenuto di ogni lista aperta, con data di aggiornamento, e MUST mostrarli offline in sola lettura con l'indicazione che sono dati salvati. Offline "Stampa PDF" e "Condividi su WhatsApp" MUST restare disponibili sui dati salvati.

#### Scenario: Lista consultata al supermercato senza rete
- **WHEN** l'utente apre la lista "Supermercato" in modalità aereo dopo averla aperta online
- **THEN** l'app mostra gli articoli dell'ultimo aggiornamento con l'indicazione "Offline · dati del 08/12 alle 10:37"

#### Scenario: Stampa offline
- **WHEN** offline l'utente sceglie "Stampa PDF" sulla lista salvata "Supermercato"
- **THEN** l'app genera il PDF con gli articoli da acquistare dei dati salvati

#### Scenario: Lista mai aperta
- **WHEN** offline l'utente apre una lista che su quel dispositivo non ha mai aperto
- **THEN** l'app mostra "Dati non disponibili offline" invece di una lista vuota

#### Scenario: Ritorno online
- **WHEN** torna la connessione
- **THEN** l'app ricarica la lista dal server e toglie l'indicazione offline

### Requirement: Modifica delle liste della spesa solo online
Creazione, rinomina ed eliminazione delle liste, aggiunta, modifica, spunta ed eliminazione degli articoli e "Rimuovi acquistati" MUST richiedere la connessione: offline l'app indica "Serve la connessione" e non salva né mette in coda nulla.

#### Scenario: Spunta offline
- **WHEN** offline l'utente tocca la casella di "Latte"
- **THEN** l'app mostra "Serve la connessione" e "Latte" resta da acquistare

#### Scenario: Nuovo articolo offline
- **WHEN** offline l'utente tocca "+" nella lista "Supermercato"
- **THEN** l'app mostra "Serve la connessione" e non apre la modale
