# abitazioni Specification

## Purpose
TBD - created by archiving change setup-fondamenta. Update Purpose after archive.

## Requirements

### Requirement: Abitazione come contenitore dei dati
Il sistema MUST organizzare tutti i dati economici (categorie, modalità di pagamento,
movimenti, utenze, bollette) per Abitazione. Ogni abitazione ha un `Id` numerico
generato da identity, un nome e una descrizione/indirizzo opzionale.

#### Scenario: Dati separati per abitazione
- **WHEN** l'utente è membro di "Casa Milano" e "Casa al mare" e registra una spesa in "Casa al mare"
- **THEN** la spesa compare solo nell'elenco di "Casa al mare"

### Requirement: Appartenenza degli utenti alle abitazioni
Il sistema SHALL gestire una relazione molti-a-molti tra Utente e Abitazione
tramite l'entità `MembroAbitazione`, con ruolo Amministratore o Membro.
Un utente non può comparire due volte nella stessa abitazione.

#### Scenario: Più utenti nella stessa abitazione
- **WHEN** Mario e Anna sono entrambi membri di "Casa Milano"
- **THEN** entrambi vedono e modificano gli stessi movimenti, bollette e anagrafiche

#### Scenario: Utente in più abitazioni
- **WHEN** Mario è Amministratore di "Casa Milano" e Membro di "Casa genitori"
- **THEN** `GET /api/v1/me` restituisce entrambe le abitazioni con il rispettivo ruolo

### Requirement: Prima abitazione al primo accesso
Al primo accesso di un nuovo utente il sistema SHALL creare un'abitazione
chiamata "Casa mia" con l'utente come Amministratore, nella stessa transazione
della creazione dell'utente.

#### Scenario: Primo accesso
- **WHEN** un nuovo utente completa il login
- **THEN** esiste un'abitazione "Casa mia" con un solo membro, l'utente, con ruolo Amministratore

### Requirement: Abitazione corrente nelle API
Le API sui dati di dominio SHALL essere esposte sotto
`/api/v1/abitazioni/{abitazioneId}/...` e MUST verificare che l'utente
autenticato sia membro dell'abitazione indicata.

#### Scenario: Utente non membro
- **WHEN** un utente chiama `GET /api/v1/abitazioni/{id}/movimenti` per un'abitazione di cui non è membro
- **THEN** il sistema risponde 404 senza rivelare se l'abitazione esiste

#### Scenario: Abitazione inesistente
- **WHEN** un utente chiama una rotta con un `abitazioneId` che non esiste
- **THEN** il sistema risponde 404

### Requirement: Riferimenti nella stessa abitazione
Il sistema MUST rifiutare qualunque riferimento a un'entità che appartiene a
un'abitazione diversa da quella della rotta.

#### Scenario: Riferimento incrociato
- **WHEN** un utente, membro di entrambe le abitazioni, registra in "Casa Milano"
  un movimento con una categoria di "Casa al mare"
- **THEN** il sistema risponde 400 e non salva nulla

### Requirement: Selezione dell'abitazione corrente nell'app
L'app SHALL ricordare sul dispositivo l'ultima abitazione selezionata e
consentire di cambiarla dall'intestazione.

#### Scenario: Una sola abitazione
- **WHEN** l'utente è membro di una sola abitazione
- **THEN** l'app la usa direttamente e il selettore mostra solo il nome

#### Scenario: Cambio abitazione
- **WHEN** l'utente seleziona "Casa al mare" dal selettore
- **THEN** tutte le schede ricaricano i dati di "Casa al mare"
- **AND** alla riapertura dell'app "Casa al mare" è ancora selezionata

#### Scenario: Abitazione non più accessibile
- **WHEN** l'abitazione memorizzata sul dispositivo non è più tra quelle dell'utente
- **THEN** l'app seleziona la prima abitazione disponibile
