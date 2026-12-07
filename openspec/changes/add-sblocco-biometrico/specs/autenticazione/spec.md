# Spec Delta

## MODIFIED Requirements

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
