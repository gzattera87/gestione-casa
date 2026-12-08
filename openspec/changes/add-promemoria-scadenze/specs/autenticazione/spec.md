# Spec Delta

## ADDED Requirements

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
