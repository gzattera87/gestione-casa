# Spec Delta

## ADDED Requirements

### Requirement: Fornitore abituale della categoria
Ogni membro MUST poter indicare per una categoria, di entrata o di uscita, un fornitore abituale
opzionale, scelto tra i fornitori attivi dell'abitazione. La categoria restituisce Id e nome del
fornitore abituale. Un fornitore disattivato già associato resta accettato in modifica, ma non si
può associare ex novo.

#### Scenario: Associazione fornitore
- **WHEN** l'utente imposta "Esselunga" come fornitore abituale di "Spesa alimentare"
- **THEN** il sistema salva l'associazione e la categoria riporta `fornitoreId` e
  `fornitoreNome` "Esselunga"

#### Scenario: Rimozione fornitore
- **WHEN** l'utente salva la categoria senza fornitore abituale
- **THEN** la categoria non ha più un fornitore abituale

#### Scenario: Fornitore disattivato
- **WHEN** l'utente associa a una categoria un fornitore disattivato non già associato
- **THEN** il sistema risponde 400 indicando il campo `fornitoreId`

#### Scenario: Fornitore disattivato già associato
- **WHEN** l'utente modifica il colore di "Spesa alimentare", il cui fornitore abituale
  "Esselunga" è stato disattivato, senza cambiare fornitore
- **THEN** il sistema salva la modifica e mantiene "Esselunga"

#### Scenario: Fornitore di un'altra abitazione
- **WHEN** l'utente associa a una categoria di "Casa Milano" l'Id di un fornitore di "Casa al mare"
- **THEN** il sistema risponde 400 e non salva nulla

#### Scenario: Categoria di sistema
- **WHEN** l'utente imposta un fornitore abituale per la categoria di sistema "Utenze"
- **THEN** il sistema la accetta, come per la modalità abituale

#### Scenario: Modulo della categoria
- **WHEN** l'utente apre il modulo di una categoria
- **THEN** sotto la modalità abituale trova il campo "Fornitore abituale" con i fornitori attivi
  e l'opzione "Nessuno"
