# Spec Delta

## MODIFIED Requirements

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

## ADDED Requirements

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
