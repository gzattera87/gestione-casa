# promemoria-scadenze Specification

## Purpose

Avvisa i membri di un'abitazione, con una notifica push sul telefono, delle bollette da
pagare in scadenza o appena scadute.

## Requirements

### Requirement: Attivazione delle notifiche sul dispositivo
L'app SHALL permettere all'utente di attivare le notifiche push sul dispositivo corrente
dalle Impostazioni, chiedendo il permesso del sistema solo dopo un'azione esplicita. Il
sistema MUST associare il dispositivo all'utente, non all'abitazione, e MUST permettere più
dispositivi per utente.

#### Scenario: Attivazione riuscita
- **WHEN** l'utente tocca "Attiva notifiche" e concede il permesso
- **THEN** il dispositivo risulta registrato e l'app mostra "Notifiche attive su questo dispositivo"

#### Scenario: Permesso negato
- **WHEN** l'utente nega il permesso o lo ha bloccato in passato
- **THEN** nessun dispositivo viene registrato e l'app spiega come riabilitarlo dalle
  impostazioni del browser

#### Scenario: iPhone senza app installata
- **WHEN** l'utente apre le Impostazioni da Safari su iPhone senza aver installato la PWA
- **THEN** l'app non offre l'attivazione e spiega di aggiungere Casa alla schermata Home

#### Scenario: Stesso dispositivo, altro account
- **WHEN** Anna attiva le notifiche su un telefono dove prima le aveva attivate Mario
- **THEN** il dispositivo riceve solo le notifiche di Anna

#### Scenario: Notifica di prova
- **WHEN** l'utente tocca "Invia notifica di prova"
- **THEN** tutti i suoi dispositivi registrati ricevono una notifica "Le notifiche di Casa funzionano"

### Requirement: Disattivazione e logout
L'utente SHALL poter disattivare le notifiche sul dispositivo corrente e rimuovere dalle
Impostazioni gli altri suoi dispositivi. Il sistema MUST NOT inviare notifiche a un
dispositivo rimosso.

#### Scenario: Disattivazione
- **WHEN** l'utente tocca "Disattiva notifiche"
- **THEN** il dispositivo non riceve più promemoria

#### Scenario: Dispositivo di un altro utente
- **WHEN** un utente chiama `DELETE /api/v1/me/dispositivi/{id}` con l'Id di un dispositivo di un altro utente
- **THEN** il sistema risponde 404

### Requirement: Preferenze per abitazione
Ogni membro SHALL poter scegliere, per ciascuna abitazione, se ricevere i promemoria delle
bollette e con quanti giorni di preavviso (1, 3 o 7). Il valore iniziale MUST essere attivo
con 3 giorni. Le preferenze MUST valere solo per quel membro.

#### Scenario: Preavviso personalizzato
- **WHEN** Mario imposta 7 giorni per "Casa Milano" e Anna lascia 3 giorni
- **THEN** Mario riceve il preavviso 7 giorni prima e Anna 3 giorni prima

#### Scenario: Promemoria disattivati per un'abitazione
- **WHEN** Mario disattiva i promemoria di "Casa genitori"
- **THEN** riceve ancora quelli di "Casa Milano" e nessuno di "Casa genitori"

#### Scenario: Preavviso non valido
- **WHEN** il client invia un preavviso di 5 giorni
- **THEN** il sistema risponde 400

### Requirement: Promemoria delle bollette
Ogni giorno alle 9:00 (ora italiana) il sistema SHALL inviare ai membri con promemoria
attivi un promemoria per ogni bolletta non pagata e con importo positivo: di preavviso
quando mancano al più i giorni scelti alla scadenza, il giorno della scadenza, e una volta
dopo la scadenza se non è stata pagata (entro 7 giorni). Le bollette pagate o a credito
MUST NOT generare promemoria.

#### Scenario: Preavviso
- **WHEN** la bolletta "Luce casa" da 118,60 € scade il 20/01/2027, non è pagata e Anna ha 3
  giorni di preavviso
- **THEN** il 17/01/2027 alle 9:00 Anna riceve "Luce casa: 118,60 € entro mercoledì 20/01"

#### Scenario: Scade oggi
- **WHEN** la stessa bolletta non è pagata il 20/01/2027
- **THEN** quel giorno Anna riceve "Luce casa: 118,60 € scade oggi"

#### Scenario: Scaduta
- **WHEN** la bolletta non è pagata il 21/01/2027
- **THEN** quel giorno Anna riceve "Luce casa: 118,60 € scaduta ieri"
- **AND** nei giorni successivi non riceve altri promemoria per quella bolletta

#### Scenario: Bolletta pagata
- **WHEN** Mario paga la bolletta il 18/01/2027
- **THEN** nessun membro riceve i promemoria del 20 e del 21/01/2027

#### Scenario: Bolletta registrata in ritardo
- **WHEN** una bolletta con scadenza 20/01/2027 viene registrata il 19/01/2027 e il
  preavviso è di 3 giorni
- **THEN** il 19/01/2027 alle 9:00 non è ancora registrata; il 20/01 il membro riceve solo
  "scade oggi"

#### Scenario: Conguaglio a credito
- **WHEN** una bolletta ha importo negativo
- **THEN** non genera promemoria

### Requirement: Un solo invio e raggruppamento
Il sistema MUST inviare ogni promemoria (bolletta, membro, tipo) al più una volta, anche se
l'esecuzione giornaliera è ripetuta. Le bollette della stessa abitazione dovute nello stesso
giorno SHALL essere raggruppate in un'unica notifica per membro, inviata a tutti i suoi
dispositivi.

#### Scenario: Esecuzione ripetuta
- **WHEN** l'esecuzione delle 9:00 viene ripetuta alle 9:05
- **THEN** nessun membro riceve una seconda notifica

#### Scenario: Più bollette
- **WHEN** il 17/01/2027 Anna ha in preavviso "Luce casa" e "Gas" di "Casa Milano"
- **THEN** Anna riceve una sola notifica "2 bollette da pagare · Casa Milano"

#### Scenario: Giorno saltato
- **WHEN** l'esecuzione del 17/01/2027 non avviene e quella del 18/01/2027 sì
- **THEN** il 18/01/2027 Anna riceve il preavviso di "Luce casa"

#### Scenario: Dispositivo non più valido
- **WHEN** FCM segnala che un token non è più registrato
- **THEN** il sistema rimuove quel dispositivo e continua con gli altri

### Requirement: Apertura dalla notifica
Toccando un promemoria l'app SHALL aprirsi sulla scheda Bollette dell'abitazione a cui si
riferisce, selezionandola come abitazione corrente se l'utente ne è ancora membro.

#### Scenario: Abitazione diversa da quella corrente
- **WHEN** l'app è su "Casa al mare" e Mario tocca un promemoria di "Casa Milano"
- **THEN** l'app seleziona "Casa Milano" e mostra la scheda Bollette

#### Scenario: Notifica con app in primo piano
- **WHEN** arriva un promemoria mentre l'app è aperta
- **THEN** l'app mostra un messaggio non bloccante con il pulsante "Apri"

### Requirement: Esecuzione pianificata protetta
L'esecuzione giornaliera SHALL essere avviata solo dallo scheduler configurato, tramite un
endpoint interno che MUST rifiutare con 401 qualunque richiesta senza un token OIDC valido
del service account dello scheduler, compresi i token degli utenti dell'app.

#### Scenario: Token utente
- **WHEN** un utente autenticato chiama `POST /internal/promemoria/esegui` con il suo token Firebase
- **THEN** il sistema risponde 401 e non invia nulla

#### Scenario: Scheduler
- **WHEN** Cloud Scheduler chiama l'endpoint con il token OIDC del suo service account
- **THEN** il sistema esegue i promemoria e risponde 200 con il riepilogo

### Requirement: Isolamento dei promemoria tra abitazioni
I promemoria MUST riguardare solo le bollette delle abitazioni di cui il destinatario è
membro al momento dell'invio, e le preferenze MUST essere leggibili e modificabili solo da
membri dell'abitazione.

#### Scenario: Membro rimosso
- **WHEN** Anna viene rimossa da "Casa Milano" il 16/01/2027
- **THEN** il 17/01/2027 Anna non riceve promemoria per le bollette di "Casa Milano"

#### Scenario: Preferenze di un'abitazione non propria
- **WHEN** un utente chiama `PUT /api/v1/abitazioni/{abitazioneId}/notifiche/preferenze` per
  un'abitazione di cui non è membro
- **THEN** il sistema risponde 404
