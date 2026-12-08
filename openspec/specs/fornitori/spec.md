# fornitori Specification

## Purpose

Censire i fornitori e gli esercenti dell'abitazione (supermercati, negozi, gestori di luce, gas,
internet...) per indicare dove si spende, da collegare a categorie, movimenti, ricorrenze e utenze.

## Requirements

### Requirement: Gestione fornitori
Ogni membro MUST poter creare, modificare e consultare i fornitori dell'abitazione. Ogni
fornitore ha un nome (massimo 80 caratteri) e note opzionali (massimo 500 caratteri).

#### Scenario: Creazione fornitore
- **WHEN** l'utente crea il fornitore "Esselunga"
- **THEN** il sistema lo salva con un `Id` numerico generato e attivo
- **AND** il fornitore compare nell'elenco dei fornitori dell'abitazione, ordinato per nome

#### Scenario: Nome mancante
- **WHEN** l'utente crea un fornitore con nome vuoto o di soli spazi
- **THEN** il sistema risponde 400 indicando il campo `nome`

#### Scenario: Nome duplicato
- **WHEN** l'utente crea "esselunga" e nell'abitazione esiste già "Esselunga"
  (confronto senza distinzione maiuscole/minuscole)
- **THEN** il sistema risponde 409 con un messaggio chiaro

#### Scenario: Fornitori condivisi tra membri
- **WHEN** Anna crea "Esselunga" in "Casa Milano"
- **THEN** Mario, membro di "Casa Milano", lo vede e può usarlo

### Requirement: Disattivazione invece di cancellazione
Il sistema MUST disattivare, e non cancellare, un fornitore usato da movimenti, movimenti
ricorrenti, categorie o utenze. Un fornitore mai usato SHALL essere cancellato. Un fornitore
disattivato MUST NOT essere proposto per nuovi dati e SHALL poter essere riattivato.

#### Scenario: Eliminazione di un fornitore usato
- **WHEN** l'utente elimina "Esselunga", indicato in alcuni movimenti
- **THEN** il sistema imposta il fornitore come non attivo
- **AND** i movimenti esistenti continuano a mostrare "Esselunga"
- **AND** "Esselunga" non è più proposto nel modulo di nuovo movimento

#### Scenario: Eliminazione di un fornitore mai usato
- **WHEN** l'utente elimina un fornitore non indicato in nessun dato
- **THEN** il sistema lo cancella

#### Scenario: Riattivazione
- **WHEN** l'utente riattiva "Esselunga"
- **THEN** il fornitore torna proposto nei nuovi movimenti

### Requirement: Pagina Fornitori nell'app
L'app SHALL offrire in Impostazioni la pagina "Fornitori" con l'elenco dei fornitori attivi,
l'opzione per mostrare anche i disattivati, la ricerca per nome e un modulo per creare e
modificare un fornitore. Offline l'elenco SHALL mostrare gli ultimi dati scaricati.

#### Scenario: Ricerca
- **WHEN** l'utente scrive "esse" nella ricerca della pagina Fornitori
- **THEN** vede solo i fornitori il cui nome contiene "esse", senza distinzione maiuscole/minuscole

#### Scenario: Fornitori offline
- **WHEN** l'utente apre la pagina Fornitori senza connessione dopo averla aperta online
- **THEN** vede l'ultimo elenco scaricato e non può creare o modificare fornitori

### Requirement: Isolamento fornitori tra abitazioni
Il sistema MUST rendere i fornitori visibili e modificabili solo dai membri dell'abitazione a cui
appartengono, e MUST rifiutare in qualsiasi dato il riferimento a un fornitore di un'altra
abitazione.

#### Scenario: Utente non membro
- **WHEN** un utente chiama `GET /api/v1/abitazioni/{abitazioneId}/fornitori` per
  un'abitazione di cui non è membro
- **THEN** il sistema risponde 404

#### Scenario: Fornitore di un'altra abitazione
- **WHEN** un membro di "Casa Milano" chiama `GET /api/v1/abitazioni/{idCasaMilano}/fornitori/{id}`
  con l'Id di un fornitore di "Casa al mare"
- **THEN** il sistema risponde 404

#### Scenario: Riferimento a un fornitore di un'altra abitazione
- **WHEN** si registra in "Casa Milano" un movimento con l'Id di un fornitore di "Casa al mare"
- **THEN** il sistema risponde 400 indicando il campo `fornitoreId` e non salva nulla
