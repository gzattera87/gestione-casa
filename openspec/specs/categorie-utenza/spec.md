# categorie-utenza Specification

## Purpose

Classificare le utenze dell'abitazione con categorie configurabili (es. "Spesa energetica") per
analizzare insieme le spese e i conguagli di utenze diverse.

## Requirements

### Requirement: Gestione categorie utenze
Ogni membro MUST poter creare, modificare e consultare le categorie utenze dell'abitazione. Ogni
categoria utenza ha un nome (massimo 60 caratteri) ed è indipendente dalle categorie dei
movimenti.

#### Scenario: Creazione
- **WHEN** l'utente crea la categoria utenza "Servizi"
- **THEN** il sistema la salva con un `Id` numerico generato e attiva
- **AND** la categoria non compare tra le categorie dei movimenti

#### Scenario: Nome mancante o troppo lungo
- **WHEN** l'utente crea una categoria utenza con nome di soli spazi o di oltre 60 caratteri
- **THEN** il sistema risponde 400 indicando il campo `nome`

#### Scenario: Nome duplicato
- **WHEN** l'utente crea "spesa energetica" e nell'abitazione esiste "Spesa energetica"
- **THEN** il sistema risponde 409

### Requirement: Categoria utenza iniziale
Il sistema SHALL creare la categoria utenza "Spesa energetica" in ogni nuova abitazione e, una
sola volta, in ogni abitazione esistente, assegnandola lì alle utenze di tipo Luce e Gas. La
categoria SHALL essere modificabile ed eliminabile come le altre.

#### Scenario: Nuova abitazione
- **WHEN** viene creata un'abitazione
- **THEN** l'elenco delle categorie utenze contiene "Spesa energetica"

#### Scenario: Abitazione esistente
- **WHEN** viene introdotta la funzione in un'abitazione con le utenze "Luce casa", "Gas" e "Fibra"
- **THEN** "Luce casa" e "Gas" hanno categoria "Spesa energetica" e "Fibra" non ha categoria

### Requirement: Disattivazione categoria utenza
Il sistema MUST disattivare, e non cancellare, una categoria utenza assegnata ad almeno
un'utenza. Una categoria mai assegnata SHALL essere cancellata. Una categoria disattivata MUST
NOT essere proposta per nuove assegnazioni e SHALL poter essere riattivata.

#### Scenario: Eliminazione di una categoria usata
- **WHEN** l'utente elimina "Spesa energetica", assegnata a "Luce casa"
- **THEN** il sistema la disattiva e "Luce casa" continua a riportarla

#### Scenario: Eliminazione di una categoria mai usata
- **WHEN** l'utente elimina una categoria utenza non assegnata
- **THEN** il sistema la cancella

#### Scenario: Riattivazione
- **WHEN** l'utente riattiva una categoria utenza disattivata
- **THEN** la categoria torna proposta nel modulo dell'utenza

### Requirement: Isolamento categorie utenze tra abitazioni
Il sistema MUST rendere le categorie utenze visibili e modificabili solo dai membri
dell'abitazione, e MUST rifiutare il riferimento a una categoria di un'altra abitazione.

#### Scenario: Utente non membro
- **WHEN** un utente chiama `GET /api/v1/abitazioni/{abitazioneId}/categorie-utenza` per
  un'abitazione di cui non è membro
- **THEN** il sistema risponde 404

#### Scenario: Categoria di un'altra abitazione
- **WHEN** si salva in "Casa Milano" un'utenza con l'Id di una categoria utenza di "Casa al mare"
- **THEN** il sistema risponde 400 indicando il campo `categoriaUtenzaId` e non salva nulla

### Requirement: Pagina Categorie utenze nell'app
L'app SHALL offrire in Impostazioni la pagina "Categorie utenze" con l'elenco, l'opzione per
mostrare anche le disattivate e un modulo per creare e modificare. Offline SHALL mostrare gli
ultimi dati scaricati senza permettere modifiche.

#### Scenario: Gestione dalla pagina
- **WHEN** l'utente rinomina "Spesa energetica" in "Energia" dalla pagina
- **THEN** elenco utenze, modulo utenza e dashboard mostrano "Energia"

#### Scenario: Offline
- **WHEN** l'utente apre la pagina senza connessione dopo averla aperta online
- **THEN** vede l'ultimo elenco scaricato e il tentativo di modifica mostra "Serve la connessione"
