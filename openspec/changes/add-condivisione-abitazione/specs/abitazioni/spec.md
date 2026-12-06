## ADDED Requirements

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
