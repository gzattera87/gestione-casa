# Spec Delta

## MODIFIED Requirements

### Requirement: Disattivazione invece di cancellazione
Il sistema MUST disattivare, e non cancellare, una modalità usata da movimenti, oppure
indicata come modalità abituale da un'utenza o da una categoria.

#### Scenario: Eliminazione di modalità usata
- **WHEN** l'utente elimina una modalità con movimenti associati
- **THEN** il sistema imposta `Attiva = false` e, se era predefinita, toglie il flag

#### Scenario: Eliminazione di modalità mai usata
- **WHEN** l'utente elimina una modalità senza movimenti
- **THEN** il sistema la cancella

#### Scenario: Modalità abituale di una categoria
- **WHEN** l'utente elimina "Bancomat", senza movimenti ma modalità abituale di "Spesa alimentare"
- **THEN** il sistema imposta `Attiva = false` e la categoria mantiene l'associazione
- **AND** il nuovo movimento in "Spesa alimentare" propone la modalità predefinita
