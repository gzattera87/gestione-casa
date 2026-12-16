# Spec Delta

## ADDED Requirements

### Requirement: Categoria dell'utenza
Ogni membro MUST poter assegnare a un'utenza una categoria utenza facoltativa, scelta tra quelle
attive dell'abitazione; una categoria disattivata già assegnata resta accettata in modifica.
L'utenza SHALL restituire Id e nome della categoria, mostrata nell'elenco delle utenze.

#### Scenario: Assegnazione
- **WHEN** l'utente assegna "Spesa energetica" a "Luce casa"
- **THEN** l'utenza riporta `categoriaUtenzaId` e `categoriaUtenzaNome` e l'elenco delle utenze
  mostra "Spesa energetica"

#### Scenario: Nessuna categoria
- **WHEN** l'utente crea "Fibra" senza indicare la categoria
- **THEN** il sistema la salva con `categoriaUtenzaId` nullo

#### Scenario: Categoria disattivata nuova
- **WHEN** l'utente assegna a un'utenza una categoria disattivata non già assegnata
- **THEN** il sistema risponde 400 indicando il campo `categoriaUtenzaId`

#### Scenario: Categoria di un'altra abitazione
- **WHEN** si crea in "Casa Milano" un'utenza con una categoria di "Casa al mare"
- **THEN** il sistema risponde 400 e non salva nulla
