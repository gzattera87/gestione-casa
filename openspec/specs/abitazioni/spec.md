# abitazioni Specification

## Purpose
Organizzare tutti i dati economici della casa per abitazione e permettere a più persone di gestirli insieme: creare e selezionare abitazioni, invitare membri tramite link, gestirne i ruoli e garantire che ogni abitazione abbia sempre almeno un Amministratore.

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

### Requirement: Creazione di altre abitazioni
Un utente autenticato MUST poter creare una nuova abitazione indicando nome e
indirizzo opzionale; diventa automaticamente Amministratore.

#### Scenario: Nuova abitazione
- **WHEN** Mario crea "Casa al mare"
- **THEN** il sistema crea l'abitazione con un `Id` numerico generato
- **AND** Mario ne è Amministratore
- **AND** il sistema crea i dati iniziali dell'abitazione (categorie e modalità predefinite)

### Requirement: Modifica ed eliminazione dell'abitazione
Solo un Amministratore MUST poter rinominare o eliminare un'abitazione.
L'eliminazione SHALL rimuovere tutti i dati dell'abitazione e richiede la
digitazione del nome come conferma nell'app.

#### Scenario: Rinomina da parte di un Membro
- **WHEN** un utente con ruolo Membro prova a rinominare l'abitazione
- **THEN** il sistema risponde 403

#### Scenario: Eliminazione
- **WHEN** l'Amministratore elimina "Casa al mare" confermando il nome
- **THEN** l'abitazione, i suoi membri e tutti i suoi dati vengono cancellati
- **AND** l'abitazione non compare più in `GET /api/v1/me` per nessun ex membro

#### Scenario: Ultima abitazione
- **WHEN** un utente elimina o abbandona l'unica abitazione di cui è membro
- **THEN** l'app gli propone di crearne una nuova

### Requirement: Invito tramite link
Un Amministratore MUST poter generare un invito per la propria abitazione,
scegliendo il ruolo da assegnare. L'invito è un link con codice casuale non
indovinabile, valido 7 giorni e utilizzabile una sola volta.

#### Scenario: Generazione invito
- **WHEN** l'Amministratore di "Casa Milano" genera un invito con ruolo Membro
- **THEN** il sistema restituisce un link `https://<app>/invito/<codice>` e la data di scadenza
- **AND** l'app offre la condivisione nativa del link

#### Scenario: Invito da parte di un Membro
- **WHEN** un Membro prova a generare un invito
- **THEN** il sistema risponde 403

#### Scenario: Revoca invito
- **WHEN** l'Amministratore revoca un invito non ancora usato
- **THEN** il link non è più utilizzabile

### Requirement: Accettazione dell'invito
Un utente autenticato che apre un link di invito valido MUST poter vedere il nome
dell'abitazione e chi lo ha invitato, e accettare o rifiutare.

#### Scenario: Accettazione
- **WHEN** Anna apre il link, effettua il login se necessario e accetta
- **THEN** Anna diventa membro di "Casa Milano" con il ruolo dell'invito
- **AND** l'invito risulta usato
- **AND** l'app seleziona "Casa Milano" come abitazione corrente

#### Scenario: Invito scaduto, revocato o già usato
- **WHEN** un utente apre un link scaduto, revocato o già usato
- **THEN** il sistema risponde 410 e l'app mostra "Invito non più valido"

#### Scenario: Utente già membro
- **WHEN** un utente già membro accetta un invito per la stessa abitazione
- **THEN** il sistema non crea un secondo membro, risponde 200 e l'invito resta utilizzabile

### Requirement: Gestione dei membri
Tutti i membri MUST poter vedere l'elenco dei membri con nome, email e ruolo.
Solo un Amministratore MUST poter cambiare ruoli e rimuovere membri.

#### Scenario: Promozione
- **WHEN** l'Amministratore cambia il ruolo di Anna in Amministratore
- **THEN** Anna può generare inviti e gestire i membri

#### Scenario: Rimozione membro
- **WHEN** l'Amministratore rimuove Anna
- **THEN** Anna non può più accedere ai dati dell'abitazione (404)
- **AND** i movimenti e le bollette registrati da Anna restano nell'abitazione

### Requirement: Uscita volontaria
Ogni membro MUST poter abbandonare un'abitazione.

#### Scenario: Membro che esce
- **WHEN** Anna, Membro di "Casa Milano", sceglie "Abbandona abitazione"
- **THEN** Anna non è più membro e l'app seleziona un'altra sua abitazione

### Requirement: Almeno un Amministratore
Il sistema MUST impedire qualunque operazione che lasci un'abitazione con membri
ma senza Amministratori.

#### Scenario: Ultimo Amministratore esce
- **WHEN** l'unico Amministratore prova ad abbandonare un'abitazione che ha altri membri
- **THEN** il sistema risponde 409 chiedendo di nominare prima un altro Amministratore

#### Scenario: Ultimo Amministratore si declassa
- **WHEN** l'unico Amministratore cambia il proprio ruolo in Membro
- **THEN** il sistema risponde 409

#### Scenario: Unico membro esce
- **WHEN** l'unico membro, Amministratore, abbandona l'abitazione
- **THEN** il sistema elimina l'abitazione e tutti i suoi dati, dopo conferma nell'app
