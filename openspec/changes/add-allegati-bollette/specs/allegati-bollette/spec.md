# Spec Delta

## Purpose

Conserva insieme alla bolletta il documento originale (PDF o foto), consultabile da tutti
i membri dell'abitazione.

## ADDED Requirements

### Requirement: Caricamento di un allegato
Ogni membro MUST poter allegare a una bolletta dell'abitazione un file PDF, JPEG, PNG o
WebP di al massimo 10 MB, fino a 5 allegati per bolletta. Il sistema SHALL riconoscere il
tipo dal contenuto del file e non dal nome o dal tipo dichiarato dal client, e SHALL
registrare nome originale, tipo, dimensione, autore e data.

#### Scenario: PDF della bolletta
- **WHEN** l'utente allega "luce-nov-dic.pdf" di 420 KB alla bolletta di "Luce casa"
- **THEN** il sistema salva l'allegato con un `Id` numerico generato
- **AND** l'elenco degli allegati mostra "luce-nov-dic.pdf · 420 KB" con l'autore

#### Scenario: Tipo non ammesso
- **WHEN** l'utente carica un file .docx, oppure un eseguibile rinominato "bolletta.pdf"
- **THEN** il sistema risponde 415 e non salva nulla

#### Scenario: File troppo grande
- **WHEN** l'utente carica un PDF di 12 MB
- **THEN** il sistema risponde 413 e l'app mostra "Il file supera i 10 MB"

#### Scenario: Limite di allegati
- **WHEN** la bolletta ha già 5 allegati e l'utente ne carica un altro
- **THEN** il sistema risponde 409 e l'app non offre più "Allega"

#### Scenario: Documento già allegato
- **WHEN** l'utente allega alla stessa bolletta un file identico a uno già presente
- **THEN** il sistema risponde 409 "Documento già allegato"

### Requirement: Foto dal telefono
L'app SHALL permettere di scattare una foto della bolletta con la fotocamera del
dispositivo e MUST ridurre sul dispositivo le immagini più grandi di 1,5 MB o di 2000 pixel
sul lato lungo prima di inviarle, mantenendone l'orientamento.

#### Scenario: Foto ad alta risoluzione
- **WHEN** l'utente scatta una foto di 4000×3000 pixel e 5 MB
- **THEN** l'app invia un'immagine JPEG di 2000×1500 pixel e il caricamento riesce

#### Scenario: Foto verticale
- **WHEN** l'utente scatta la foto tenendo il telefono in verticale
- **THEN** l'immagine allegata appare in verticale

### Requirement: Consultazione degli allegati
Ogni membro MUST poter vedere l'elenco degli allegati di una bolletta, aprirli nell'app e
scaricarli. L'elenco delle bollette SHALL indicare quali bollette hanno allegati.

#### Scenario: Apertura di una foto
- **WHEN** l'utente tocca un allegato immagine
- **THEN** l'app mostra l'immagine a schermo intero

#### Scenario: Apertura di un PDF
- **WHEN** l'utente tocca un allegato PDF
- **THEN** l'app apre il PDF nel visualizzatore del dispositivo

#### Scenario: Indicatore nell'elenco
- **WHEN** l'utente apre la scheda Bollette e una bolletta ha 2 allegati
- **THEN** quella bolletta mostra l'icona della graffetta con 2

#### Scenario: Allegato caricato da un altro membro
- **WHEN** Anna allega una foto alla bolletta del gas
- **THEN** Mario, membro della stessa abitazione, la vede e la può aprire

### Requirement: Eliminazione degli allegati
Ogni membro MUST poter eliminare un allegato dopo una conferma. Eliminando una bolletta o
un'abitazione il sistema SHALL eliminare anche i relativi allegati e i file archiviati.

#### Scenario: Eliminazione di un allegato
- **WHEN** l'utente elimina un allegato e conferma
- **THEN** l'allegato non compare più e il suo contenuto non è più scaricabile (404)

#### Scenario: Eliminazione della bolletta
- **WHEN** l'utente elimina una bolletta con 3 allegati
- **THEN** anche i 3 allegati e i relativi file vengono eliminati

#### Scenario: Eliminazione dell'abitazione
- **WHEN** l'Amministratore elimina "Casa al mare"
- **THEN** tutti i file allegati alle bollette di "Casa al mare" vengono eliminati

### Requirement: Accesso protetto ai file
I file MUST essere accessibili solo tramite le API, a utenti autenticati membri
dell'abitazione della bolletta; l'archivio dei file MUST rifiutare qualunque accesso
diretto dai client.

#### Scenario: Accesso diretto all'archivio
- **WHEN** un client prova a leggere un file direttamente da Firebase Storage con l'SDK
  Firebase e un utente autenticato
- **THEN** l'accesso è negato dalle regole di sicurezza

#### Scenario: Richiesta senza autenticazione
- **WHEN** un client chiama l'URL del contenuto di un allegato senza token
- **THEN** il sistema risponde 401

### Requirement: Isolamento allegati tra abitazioni
Gli allegati MUST essere visibili, scaricabili ed eliminabili solo dai membri
dell'abitazione della bolletta, e un allegato MUST essere raggiungibile solo attraverso la
sua bolletta.

#### Scenario: Utente non membro
- **WHEN** un utente chiama `GET /api/v1/abitazioni/{abitazioneId}/bollette/{id}/allegati`
  per un'abitazione di cui non è membro
- **THEN** il sistema risponde 404

#### Scenario: Allegato di un'altra abitazione
- **WHEN** un membro di "Casa Milano" chiede, nella rotta di "Casa Milano", il contenuto di
  un allegato di una bolletta di "Casa al mare"
- **THEN** il sistema risponde 404 senza restituire il file

#### Scenario: Allegato di un'altra bolletta
- **WHEN** un utente chiede `.../bollette/{idA}/allegati/{allegatoId}/contenuto` con un
  allegato che appartiene alla bolletta B della stessa abitazione
- **THEN** il sistema risponde 404
