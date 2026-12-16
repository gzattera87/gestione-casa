# lookup-anagrafiche Specification

## Purpose

TBD - created by archiving change add-feature-lookups. Update Purpose after archive.

## Requirements

### Requirement: Creazione in linea di una voce di anagrafica
Ogni campo di scelta che propone voci di anagrafica (Fornitore, Categoria, Modalità di pagamento) SHALL offrire l'opzione «+ Nuovo…» che apre la modale di creazione della relativa anagrafica senza chiudere né azzerare il modulo in corso.

#### Scenario: Nuova voce creata e selezionata
- **WHEN** l'utente, nel modulo di un movimento, sceglie «+ Nuovo…» nel campo Fornitore e salva un nuovo fornitore
- **THEN** la modale di creazione si chiude, il nuovo fornitore compare nell'elenco del campo ed è selezionato, e gli altri campi del movimento mantengono i valori inseriti

#### Scenario: Creazione annullata
- **WHEN** l'utente sceglie «+ Nuovo…» e poi annulla la modale
- **THEN** il campo riprende il valore che aveva prima e nessuna anagrafica viene creata

#### Scenario: Errore di salvataggio
- **WHEN** il salvataggio della nuova voce fallisce (es. nome duplicato)
- **THEN** l'errore è mostrato nella modale di creazione, che resta aperta, e il modulo sottostante non cambia

### Requirement: Copertura dei lookup di anagrafica
L'opzione di creazione in linea SHALL essere presente in tutti i moduli che scelgono una anagrafica: movimento (categoria, modalità, fornitore, modalità di destinazione del giroconto), pagamento (modalità), ricorrenza (categoria, fornitore, modalità), categoria (modalità e fornitore abituali), utenza (categoria utenza, fornitore, modalità) e modalità di pagamento (conto). I campi Utenza non SHALL offrire la creazione in linea. Non SHALL comparire nei campi che scelgono utenti/membri né nei filtri degli elenchi.

#### Scenario: Campo utenti senza creazione
- **WHEN** l'utente apre il campo «Pagato da» o «Titolare»
- **THEN** non è presente l'opzione «+ Nuovo…»

#### Scenario: Filtro senza creazione
- **WHEN** l'utente apre il filtro «Utenza» dell'elenco bollette
- **THEN** non è presente l'opzione «+ Nuovo…»

#### Scenario: Nuovo conto dalla modalità
- **WHEN** nella modale di una modalità di pagamento l'utente sceglie «+ Nuovo…» nel campo Conto e salva "Conto deposito"
- **THEN** "Conto deposito" è selezionato nel campo Conto e gli altri campi della modalità mantengono i valori inseriti

#### Scenario: Campo intestatari senza creazione
- **WHEN** l'utente apre il campo «Intestatari» della modale di un conto
- **THEN** non è presente l'opzione «+ Nuovo…»

#### Scenario: Nuova categoria dall'utenza
- **WHEN** nella modale di un'utenza l'utente sceglie «+ Nuovo…» nel campo Categoria e salva "Servizi"
- **THEN** "Servizi" è selezionata e gli altri campi dell'utenza mantengono i valori inseriti

### Requirement: Nuova voce valida per il modulo corrente
La voce creata in linea SHALL appartenere all'abitazione corrente ed essere attiva, così da risultare subito proponibile e selezionabile nel campo da cui è stata creata e in quelli dello stesso tipo nello stesso modulo.

#### Scenario: Più campi dello stesso tipo
- **WHEN** nel modulo di un giroconto l'utente crea una nuova modalità dal campo «Da»
- **THEN** la nuova modalità è selezionata in «Da» e compare anche tra le opzioni di «A»

### Requirement: Creazione non disponibile offline
Senza connessione la scelta di «+ Nuovo…» SHALL non aprire la modale e mostrare «Serve la connessione», perché la creazione di anagrafiche richiede il server.

#### Scenario: Offline
- **WHEN** il dispositivo è offline e l'utente apre un campo di lookup
- **THEN** scegliendo «+ Nuovo…» compare «Serve la connessione», il campo resta invariato e le voci già in cache restano selezionabili
