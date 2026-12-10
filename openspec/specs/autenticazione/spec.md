# autenticazione Specification

## Purpose
Consentire l'accesso all'app solo tramite account Google (Firebase Authentication), proteggere le API richiedendo un utente autenticato, esporre il profilo dell'utente corrente e mantenere la sessione attiva sull'app tra un utilizzo e l'altro.

## Requirements

### Requirement: Accesso con account Google
Il sistema MUST consentire l'accesso esclusivamente tramite account Google
gestito da Firebase Authentication.

#### Scenario: Primo accesso riuscito
- **WHEN** un utente non ancora registrato completa il login Google
- **THEN** il sistema crea un record `Utente` con `Id` numerico generato da identity,
  il Firebase UID, l'email e il nome visualizzato
- **AND** l'app mostra la schermata principale dell'abitazione creata per lui

#### Scenario: Accesso successivo
- **WHEN** un utente già registrato completa il login Google
- **THEN** il sistema riutilizza il record `Utente` esistente senza crearne uno nuovo
- **AND** aggiorna email e nome visualizzato se sono cambiati

#### Scenario: Login annullato
- **WHEN** l'utente chiude la finestra di login Google senza completarla
- **THEN** l'app resta sulla schermata di login e non chiama le API protette

### Requirement: Protezione delle API
Le API sotto `/api/v1` SHALL richiedere un token JWT Firebase valido, emesso
per il progetto Firebase configurato.

#### Scenario: Richiesta senza token
- **WHEN** un client chiama un endpoint `/api/v1/*` senza header Authorization
- **THEN** il sistema risponde 401 con un ProblemDetails

#### Scenario: Token scaduto o di un altro progetto
- **WHEN** un client invia un token scaduto o con audience diversa dal progetto
- **THEN** il sistema risponde 401

#### Scenario: Health check pubblico
- **WHEN** un client chiama `GET /health`
- **THEN** il sistema risponde 200 senza richiedere autenticazione

### Requirement: Profilo dell'utente corrente
Il sistema MUST esporre i dati dell'utente autenticato tramite `GET /api/v1/me`,
incluse le abitazioni di cui è membro.

#### Scenario: Lettura profilo
- **WHEN** un utente autenticato chiama `GET /api/v1/me`
- **THEN** il sistema restituisce `id`, `email`, `nomeVisualizzato`
  e l'elenco `abitazioni` con `id`, `nome` e `ruolo`
- **AND** non restituisce il Firebase UID

### Requirement: Sessione persistente sull'app
L'app SHALL mantenere la sessione tra un'apertura e l'altra finché l'utente non
esce esplicitamente.

#### Scenario: Riapertura dell'app
- **WHEN** l'utente riapre la PWA dopo averla chiusa e lo sblocco biometrico
  non è attivo sul dispositivo
- **THEN** l'app mostra direttamente la schermata principale senza richiedere il login

#### Scenario: Riapertura dell'app con sblocco biometrico attivo
- **WHEN** l'utente riapre la PWA dopo averla chiusa e lo sblocco biometrico è
  attivo sul dispositivo per lui
- **THEN** l'app non richiede il login Google ma chiede la verifica biometrica
  prima di mostrare la schermata principale

#### Scenario: Logout
- **WHEN** l'utente sceglie "Esci" nelle Impostazioni
- **THEN** l'app cancella la sessione locale e torna alla schermata di login
- **AND** disattiva lo sblocco biometrico eventualmente attivo sul dispositivo

### Requirement: Logout e notifiche
Al logout l'app MUST rimuovere il dispositivo corrente dalle notifiche dell'utente prima di
chiudere la sessione, così il dispositivo non riceve più promemoria destinati a lui.

#### Scenario: Logout con notifiche attive
- **WHEN** l'utente, con le notifiche attive sul dispositivo, sceglie "Esci"
- **THEN** il dispositivo viene rimosso dalle notifiche e l'app torna alla schermata di login
- **AND** il giorno dopo il dispositivo non riceve promemoria per quell'utente

#### Scenario: Logout senza connessione
- **WHEN** l'utente esce mentre è offline
- **THEN** l'app chiude comunque la sessione ed elimina il token dal dispositivo, così FCM
  lo rifiuterà al prossimo invio e il sistema lo rimuoverà
