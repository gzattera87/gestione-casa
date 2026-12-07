# categorie Specification

## Purpose
TBD - created by archiving change add-anagrafiche. Update Purpose after archive.

## Requirements

### Requirement: Gestione categorie
Ogni membro dell'abitazione MUST poter creare, modificare e consultare le categorie dell'abitazione.
Ogni categoria ha nome, tipo (Entrata o Uscita), icona e colore opzionali,
ordine di visualizzazione.

#### Scenario: Creazione categoria
- **WHEN** l'utente crea la categoria "Spesa alimentare" di tipo Uscita
- **THEN** il sistema la salva con un `Id` numerico generato e `Attiva = true`
- **AND** la categoria compare nell'elenco delle categorie di uscita

#### Scenario: Nome duplicato
- **WHEN** l'utente crea una categoria con lo stesso nome e tipo di una categoria esistente dell'abitazione
  (confronto senza distinzione maiuscole/minuscole)
- **THEN** il sistema rifiuta l'operazione con 409 e un messaggio chiaro

#### Scenario: Stesso nome con tipo diverso
- **WHEN** esiste "Rimborsi" di tipo Uscita e l'utente crea "Rimborsi" di tipo Entrata
- **THEN** il sistema accetta la creazione

### Requirement: Tipo categoria immutabile se usata
Il sistema SHALL impedire il cambio di tipo di una categoria già usata da almeno un movimento.

#### Scenario: Cambio tipo di categoria usata
- **WHEN** l'utente cambia il tipo di una categoria con movimenti associati
- **THEN** il sistema risponde 409 e il tipo resta invariato

### Requirement: Disattivazione invece di cancellazione
Il sistema MUST disattivare, e non cancellare, una categoria usata da movimenti.
Una categoria mai usata MAY essere cancellata fisicamente.

#### Scenario: Eliminazione di categoria usata
- **WHEN** l'utente elimina una categoria con movimenti associati
- **THEN** il sistema imposta `Attiva = false`
- **AND** la categoria non è più proposta nei nuovi movimenti
- **AND** i movimenti esistenti continuano a mostrarla

#### Scenario: Eliminazione di categoria mai usata
- **WHEN** l'utente elimina una categoria senza movimenti
- **THEN** il sistema la cancella

### Requirement: Categorie iniziali
Alla creazione di un'abitazione il sistema SHALL creare un insieme di categorie predefinite modificabili.

#### Scenario: Nuova abitazione
- **WHEN** viene creata un'abitazione (anche "Casa mia" al primo accesso)
- **THEN** il sistema crea almeno: Entrate → Stipendio, Rimborsi utenze, Altre entrate;
  Uscite → Spesa alimentare, Casa, Utenze, Trasporti, Salute, Svago, Altre uscite
- **AND** "Utenze" e "Rimborsi utenze" sono marcate come categorie di sistema per le bollette

#### Scenario: Categoria di sistema
- **WHEN** l'utente prova a eliminare o cambiare tipo a una categoria di sistema
- **THEN** il sistema risponde 409; il nome resta invece modificabile

### Requirement: Isolamento categorie tra abitazioni
Il sistema MUST rendere le categorie visibili e modificabili solo dai membri dell'abitazione a cui appartengono.

#### Scenario: Categoria di un'altra abitazione
- **WHEN** un membro di "Casa Milano" chiama `GET /api/v1/abitazioni/{idCasaMilano}/categorie/{id}`
  con l'Id di una categoria di "Casa al mare"
- **THEN** il sistema risponde 404

#### Scenario: Categorie condivise tra membri
- **WHEN** Anna crea una categoria in "Casa Milano"
- **THEN** Mario, membro di "Casa Milano", la vede e può usarla
