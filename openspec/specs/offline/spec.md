# offline Specification

## Purpose

Permette di usare l'app senza connessione: consultare gli ultimi dati scaricati e
registrare movimenti che vengono inviati da soli al ritorno della rete, senza perderli e
senza doppioni.

## Requirements

### Requirement: Avvio e consultazione offline
L'app SHALL avviarsi senza connessione per un utente con sessione valida e MUST mostrare
gli ultimi dati scaricati sul dispositivo per l'abitazione corrente (anagrafiche,
movimenti dei mesi consultati, bollette), indicando che sono dati salvati e quando sono
stati aggiornati.

#### Scenario: Apertura senza rete
- **WHEN** l'utente apre l'app in modalità aereo dopo averla usata online
- **THEN** l'app mostra la scheda Movimenti con i dati salvati e l'indicazione
  "Offline · dati del 08/12 alle 10:37"

#### Scenario: Mese mai consultato
- **WHEN** offline l'utente passa a un mese che non ha mai aperto su quel dispositivo
- **THEN** l'app mostra "Dati non disponibili offline" invece di un elenco vuoto

#### Scenario: Ritorno online
- **WHEN** torna la connessione
- **THEN** l'app ricarica i dati dal server e toglie l'indicazione offline

### Requirement: Registrazione offline dei movimenti
Senza connessione, oppure quando il salvataggio fallisce per un errore di rete, l'app MUST
salvare sul dispositivo il nuovo movimento (entrata, uscita o giroconto) con le categorie e
le modalità disponibili offline e SHALL mostrarlo in cima all'elenco come "Da
sincronizzare", escluso dai totali del mese.

#### Scenario: Spesa al supermercato senza rete
- **WHEN** offline l'utente registra un'uscita di 45,30 € in "Spesa alimentare"
- **THEN** l'app chiude il modulo con "Salvato sul dispositivo, verrà inviato appena possibile"
- **AND** l'uscita compare in cima a gennaio come "Da sincronizzare"
- **AND** i totali del mese indicano "esclusi 1 movimento non sincronizzato"

#### Scenario: Rete che cade durante il salvataggio
- **WHEN** l'utente salva un movimento online e la richiesta va in timeout
- **THEN** il movimento viene messo in coda invece di mostrare un errore

#### Scenario: Modifica prima dell'invio
- **WHEN** l'utente corregge l'importo di un movimento ancora da sincronizzare
- **THEN** verrà inviato con l'importo corretto, una sola volta

#### Scenario: Eliminazione prima dell'invio
- **WHEN** l'utente elimina un movimento ancora da sincronizzare
- **THEN** il movimento non viene mai inviato al server

#### Scenario: Azioni che richiedono la rete
- **WHEN** offline l'utente prova a registrare una bolletta o a modificare un movimento già sincronizzato
- **THEN** l'app indica "Serve la connessione" e non salva nulla

### Requirement: Sincronizzazione
L'app SHALL inviare i movimenti in coda, nell'ordine in cui sono stati inseriti e
all'abitazione in cui sono stati inseriti, quando torna la connessione, all'apertura
dell'app e su richiesta ("Sincronizza ora"). In caso di errore di rete o del server MUST
ritentare più tardi con attese crescenti, senza perdere i movimenti.

#### Scenario: Ritorno della rete
- **WHEN** ci sono 3 movimenti in coda e torna la connessione
- **THEN** l'app li invia, li toglie dalla coda e aggiorna elenco e totali

#### Scenario: Server non raggiungibile
- **WHEN** l'invio fallisce con un errore 503
- **THEN** i movimenti restano in coda e l'app riprova dopo qualche secondo, poi a intervalli più lunghi

#### Scenario: App chiusa con coda
- **WHEN** l'utente chiude l'app con movimenti in coda e la riapre online il giorno dopo
- **THEN** l'app li invia all'avvio

#### Scenario: Abitazione cambiata
- **WHEN** l'utente registra offline un movimento in "Casa al mare" e poi passa a "Casa Milano"
- **THEN** alla sincronizzazione il movimento viene registrato in "Casa al mare"

### Requirement: Nessun movimento duplicato
Ogni movimento creato dall'app MUST avere una chiave generata sul dispositivo, e il sistema
MUST registrare al più un movimento per chiave nella stessa abitazione: se riceve di nuovo
una chiave già registrata SHALL rispondere con il movimento esistente senza crearne un
altro.

#### Scenario: Risposta persa
- **WHEN** il server registra un movimento ma la risposta non arriva al telefono e l'app lo reinvia
- **THEN** esiste un solo movimento e l'app lo toglie dalla coda

#### Scenario: Doppio tocco su Salva
- **WHEN** online l'utente tocca due volte "Salva" sullo stesso movimento
- **THEN** il sistema registra un solo movimento

### Requirement: Movimenti da correggere
Se il server rifiuta un movimento in coda per un motivo che un nuovo tentativo non
risolve (dati non validi, anagrafica disattivata, utente non più membro), l'app MUST
segnarlo "Da correggere" con il motivo, continuare con gli altri e SHALL permettere di
correggerlo e rinviarlo oppure di scartarlo.

#### Scenario: Categoria disattivata nel frattempo
- **WHEN** un movimento in coda usa "Palestra", disattivata da Anna mentre Mario era offline
- **THEN** il movimento risulta "Da correggere: la categoria non è più attiva"
- **AND** gli altri movimenti in coda vengono inviati

#### Scenario: Correzione
- **WHEN** l'utente apre il movimento da correggere, sceglie un'altra categoria e salva
- **THEN** il movimento torna in coda e viene inviato

#### Scenario: Non più membro
- **WHEN** Luca è stato rimosso da "Casa al mare" e aveva un movimento in coda per quella abitazione
- **THEN** il movimento risulta "Da correggere: non sei più membro di Casa al mare" e può solo essere scartato

### Requirement: Stato visibile e logout
L'app SHALL indicare quando è offline e quanti movimenti sono da sincronizzare. Il logout
con movimenti non sincronizzati MUST chiedere conferma, perché uscendo vengono eliminati
dal dispositivo insieme ai dati salvati dell'utente.

#### Scenario: Indicatori
- **WHEN** l'app è offline con 2 movimenti in coda
- **THEN** l'intestazione mostra "Offline" e "2 da sincronizzare"

#### Scenario: Logout con coda
- **WHEN** l'utente sceglie "Esci" con 2 movimenti non sincronizzati
- **THEN** l'app avvisa che andranno persi e offre "Sincronizza e esci", "Esci comunque" e "Annulla"

### Requirement: Separazione dei dati sul dispositivo
I dati salvati e la coda MUST essere separati per utente e per abitazione: un utente
MUST NOT vedere sul dispositivo dati o movimenti in coda di un altro utente, e i movimenti in
coda MUST essere inviati solo all'abitazione in cui sono stati inseriti.

#### Scenario: Altro account sullo stesso telefono
- **WHEN** Mario esce e Anna accede sullo stesso dispositivo
- **THEN** Anna non vede i dati salvati né i movimenti in coda di Mario

#### Scenario: Dati salvati di un'altra abitazione
- **WHEN** offline l'utente passa da "Casa Milano" a "Casa al mare"
- **THEN** l'app mostra solo i dati salvati di "Casa al mare"
