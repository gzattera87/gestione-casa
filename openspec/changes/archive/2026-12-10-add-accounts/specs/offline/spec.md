## ADDED Requirements

### Requirement: Conti disponibili offline
L'app SHALL salvare sul dispositivo l'elenco dei conti dell'abitazione e i saldi, con data di aggiornamento, e MUST mostrarli offline in sola lettura nella pagina Conti con l'indicazione che sono dati salvati.

#### Scenario: Consultazione dei conti senza rete
- **WHEN** l'utente apre Impostazioni → Conti in modalità aereo dopo averla aperta online
- **THEN** l'app mostra conti, intestatari e saldi dell'ultimo aggiornamento con l'indicazione "Offline · dati del 08/12 alle 10:37"

#### Scenario: Conti mai scaricati
- **WHEN** offline l'utente apre la pagina Conti su un dispositivo che non l'ha mai caricata
- **THEN** l'app mostra "Dati non disponibili offline" invece di un elenco vuoto

#### Scenario: Ritorno online
- **WHEN** torna la connessione
- **THEN** l'app ricarica conti e saldi dal server e toglie l'indicazione offline

### Requirement: Conto di una modalità offline
Offline l'app SHALL mostrare il conto collegato di ogni modalità, usando i dati salvati sul dispositivo, anche nell'elenco delle modalità e nel modulo di un movimento.

#### Scenario: Modalità con conto
- **WHEN** offline l'utente apre l'elenco delle modalità di pagamento
- **THEN** "Bancomat Mario" mostra "su Conto BancaX" come online

### Requirement: Modifica dei conti solo online
Creazione, modifica, riordino, disattivazione ed eliminazione dei conti, e collegamento di una modalità a un conto, MUST richiedere la connessione: offline l'app indica "Serve la connessione" e non salva né mette in coda nulla.

#### Scenario: Nuovo conto offline
- **WHEN** offline l'utente tocca "+" nella pagina Conti
- **THEN** l'app mostra "Serve la connessione" e non apre la modale

#### Scenario: Nuovo conto in linea offline
- **WHEN** offline l'utente sceglie «+ Nuovo…» nel campo Conto della modalità
- **THEN** compare "Serve la connessione" e il campo resta invariato

#### Scenario: Movimenti offline e saldi
- **WHEN** offline l'utente registra un movimento con una modalità collegata a un conto
- **THEN** il movimento viene messo in coda come gli altri e i saldi mostrati non lo includono finché non è sincronizzato
