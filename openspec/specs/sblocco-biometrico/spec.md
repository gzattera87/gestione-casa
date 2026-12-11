# sblocco-biometrico Specification

## Purpose

Protegge l'app sul dispositivo mobile con un blocco locale sbloccabile tramite
la biometria del dispositivo (impronta digitale o Face ID), senza ripetere il
login Google a ogni apertura.

## Requirements

### Requirement: Disponibilità dell'opzione
L'app MUST mostrare l'opzione "Sblocco con impronta / Face ID" nelle
Impostazioni solo se il dispositivo è mobile e dispone di un autenticatore di
piattaforma con verifica dell'utente (impronta, volto). Negli altri casi
l'opzione MUST NOT essere visibile.

#### Scenario: Smartphone con biometria configurata
- **WHEN** un utente autenticato apre le Impostazioni da uno smartphone con
  impronta o Face ID configurati
- **THEN** l'app mostra l'opzione "Sblocco con impronta / Face ID", disattivata

#### Scenario: Computer desktop
- **WHEN** un utente apre le Impostazioni da un browser desktop
- **THEN** l'app non mostra l'opzione di sblocco biometrico

#### Scenario: Smartphone senza biometria
- **WHEN** un utente apre le Impostazioni da uno smartphone senza autenticatore
  biometrico disponibile o da un contesto non sicuro (non HTTPS)
- **THEN** l'app non mostra l'opzione di sblocco biometrico

### Requirement: Attivazione dello sblocco biometrico
L'app SHALL attivare lo sblocco biometrico solo dopo che l'utente ha completato
con successo una verifica biometrica sul dispositivo. Se la verifica fallisce o
viene annullata, l'opzione MUST restare disattivata.

#### Scenario: Attivazione riuscita
- **WHEN** l'utente attiva l'opzione e completa la verifica con impronta o Face ID
- **THEN** l'opzione risulta attiva e l'app mostra una conferma
- **AND** dalla prossima apertura l'app chiede lo sblocco biometrico

#### Scenario: Attivazione annullata
- **WHEN** l'utente attiva l'opzione ma annulla o fallisce la verifica biometrica
- **THEN** l'opzione resta disattivata e l'app mostra un messaggio non bloccante

### Requirement: Sblocco all'avvio
Con lo sblocco biometrico attivo per l'utente della sessione, all'avvio l'app
MUST chiedere la verifica biometrica prima di mostrare qualsiasi pagina con dati
e prima di chiamare le API protette. Fa eccezione la ricarica dell'app entro il
tempo di blocco dall'ultima uscita in background: va trattata come un ritorno
dal background e MUST NOT chiedere la verifica.

#### Scenario: Avvio con sblocco riuscito
- **WHEN** l'utente apre l'app con lo sblocco attivo e completa la verifica
- **THEN** l'app mostra la schermata principale

#### Scenario: Nessuna API prima dello sblocco
- **WHEN** l'app è avviata con lo sblocco attivo e la verifica non è ancora completata
- **THEN** l'app non chiama alcun endpoint `/api/v1/*` e non mostra dati dell'abitazione

#### Scenario: Sblocco non attivo
- **WHEN** l'utente apre l'app con una sessione valida e lo sblocco non attivo
- **THEN** l'app mostra direttamente la schermata principale senza chiedere la biometria

#### Scenario: Ricarica entro il tempo di blocco
- **GIVEN** l'app è sbloccata e il tempo di blocco è 5 minuti
- **WHEN** l'utente passa a un'altra app, il sistema scarica la PWA dalla memoria
  e l'utente la riapre dopo 2 minuti
- **THEN** l'app non chiede la biometria e mostra subito i dati

#### Scenario: Ricarica oltre il tempo di blocco
- **GIVEN** l'app è sbloccata e il tempo di blocco è 5 minuti
- **WHEN** l'utente lascia l'app e la riapre dopo 6 minuti, con la pagina ricaricata
- **THEN** l'app chiede la biometria prima di mostrare dati e chiamare le API

#### Scenario: Apertura senza uscita registrata
- **WHEN** l'app viene avviata con lo sblocco attivo e non c'è un'uscita in
  background registrata (primo avvio, ricarica a pagina visibile, uscita già
  consumata)
- **THEN** l'app chiede la biometria

### Requirement: Sblocco al ritorno dal background
Con lo sblocco attivo, l'app MUST bloccarsi di nuovo quando torna in primo
piano dopo un'assenza in background più lunga del tempo di blocco scelto
dall'utente (predefinito 5 minuti). Finché la verifica non riesce, l'app copre
i contenuti. La pagina aperta MUST restare quella di prima. La verifica
biometrica in corso MUST NOT contare come assenza.

#### Scenario: Ritorno dopo una lunga assenza
- **GIVEN** il tempo di blocco è 5 minuti
- **WHEN** l'app torna in primo piano dopo più di 5 minuti in background
- **THEN** l'app mostra la schermata di sblocco sopra la pagina aperta
- **AND** dopo la verifica riuscita l'utente ritrova la stessa pagina

#### Scenario: Ritorno immediato
- **GIVEN** il tempo di blocco è 5 minuti
- **WHEN** l'app torna in primo piano dopo 4 minuti in background
- **THEN** l'app non chiede lo sblocco

#### Scenario: Tempo di blocco "Subito"
- **GIVEN** il tempo di blocco è "Subito"
- **WHEN** l'app torna in primo piano dopo un'assenza qualsiasi
- **THEN** l'app mostra la schermata di sblocco

#### Scenario: Prompt biometrico di sistema
- **GIVEN** il tempo di blocco è "Subito"
- **WHEN** durante lo sblocco il prompt biometrico di sistema nasconde
  temporaneamente l'app e la verifica riesce
- **THEN** l'app resta sbloccata

### Requirement: Fallback in caso di verifica fallita
La schermata di sblocco SHALL offrire "Riprova" e "Esci e accedi con Google".
Uscire MUST chiudere la sessione e disattivare lo sblocco sul dispositivo, così
l'utente può rientrare con il solo login Google.

#### Scenario: Verifica annullata o fallita
- **WHEN** l'utente annulla o fallisce la verifica biometrica
- **THEN** l'app resta bloccata, senza mostrare dati, e offre "Riprova"
  e "Esci e accedi con Google"

#### Scenario: Uscita dalla schermata di sblocco
- **WHEN** l'utente sceglie "Esci e accedi con Google"
- **THEN** l'app chiude la sessione, disattiva lo sblocco biometrico e mostra
  la schermata di login

#### Scenario: Credenziale non più valida sul dispositivo
- **WHEN** la biometria del dispositivo è stata rimossa o la credenziale non è
  più utilizzabile
- **THEN** la verifica fallisce e l'utente può comunque uscire e rientrare con Google

### Requirement: Disattivazione dello sblocco biometrico
L'utente SHALL poter disattivare lo sblocco biometrico dalle Impostazioni.
Dopo la disattivazione l'app MUST NOT chiedere più la verifica biometrica.

#### Scenario: Disattivazione
- **WHEN** l'utente disattiva l'opzione nelle Impostazioni
- **THEN** alla prossima apertura l'app mostra direttamente la schermata principale

### Requirement: Ambito della preferenza
Lo sblocco biometrico MUST valere solo sul dispositivo su cui è stato attivato
e solo per l'utente che l'ha attivato. Non dipende dall'abitazione corrente.

#### Scenario: Altro utente sullo stesso dispositivo
- **WHEN** sullo stesso dispositivo accede con Google un utente diverso da quello
  che ha attivato lo sblocco
- **THEN** l'app non chiede la biometria a quell'utente e l'opzione risulta
  disattivata per lui

#### Scenario: Cambio di abitazione
- **WHEN** l'utente sbloccato passa a un'altra abitazione di cui è membro
- **THEN** l'app non chiede un nuovo sblocco

#### Scenario: Altro dispositivo
- **WHEN** l'utente che ha attivato lo sblocco sul telefono apre l'app da un
  altro dispositivo
- **THEN** l'app non chiede la biometria su quel dispositivo

### Requirement: Scelta del tempo di blocco
Con lo sblocco biometrico attivo, le Impostazioni SHALL permettere di scegliere
il tempo di blocco tra: Subito, 1 minuto, 5 minuti, 15 minuti, 30 minuti. Il
valore predefinito MUST essere 5 minuti, anche per chi ha già attivato lo
sblocco. La scelta vale solo sul dispositivo e per l'utente che ha attivato lo
sblocco. Disattivando lo sblocco, la scelta si perde.

#### Scenario: Valore predefinito
- **WHEN** l'utente attiva lo sblocco biometrico
- **THEN** le Impostazioni mostrano il tempo di blocco "5 minuti"

#### Scenario: Configurazione esistente senza tempo di blocco
- **GIVEN** lo sblocco era già attivo prima di questa modifica
- **WHEN** l'utente apre l'app aggiornata
- **THEN** il tempo di blocco in uso è 5 minuti

#### Scenario: Modifica del tempo di blocco
- **WHEN** l'utente sceglie "15 minuti" nelle Impostazioni
- **THEN** la scelta resta salvata sul dispositivo anche dopo il riavvio dell'app
- **AND** l'app si blocca solo dopo più di 15 minuti in background

#### Scenario: Sblocco non attivo
- **WHEN** lo sblocco biometrico è disattivato
- **THEN** le Impostazioni non mostrano la scelta del tempo di blocco

#### Scenario: Indipendente dall'abitazione
- **WHEN** l'utente passa a un'altra abitazione di cui è membro
- **THEN** il tempo di blocco resta quello scelto, senza nuovo sblocco e senza
  chiamate alle API
