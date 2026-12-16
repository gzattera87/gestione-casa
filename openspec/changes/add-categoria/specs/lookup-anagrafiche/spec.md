# Spec Delta

## MODIFIED Requirements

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
