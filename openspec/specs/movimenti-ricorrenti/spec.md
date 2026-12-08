# movimenti-ricorrenti Specification

## Purpose

Permette di descrivere una volta sola le entrate e le uscite che si ripetono (affitto,
abbonamenti, rate, stipendio) e di registrarle in automatico alla loro scadenza.

## Requirements

### Requirement: Definizione di un movimento ricorrente
Ogni membro MUST poter creare, modificare e consultare i movimenti ricorrenti
dell'abitazione. Una ricorrenza ha nome univoco nell'abitazione, i dati del movimento
(tipo, importo positivo, categoria dello stesso tipo, modalità, destinazione per i
giroconti, descrizione opzionale) e una regola di ripetizione: frequenza (Settimanale,
Mensile, Annuale), intervallo da 1 a 52, data di inizio e, in alternativa, una data di fine
o un numero di occorrenze.

#### Scenario: Affitto mensile
- **WHEN** l'utente crea "Affitto", uscita di 750 € in "Casa" con "Conto corrente",
  mensile, intervallo 1, dal 05/01/2027 senza fine
- **THEN** il sistema la salva con un `Id` numerico generato, attiva
- **AND** la ricorrenza riporta come prossime date 05/01/2027, 05/02/2027, 05/03/2027

#### Scenario: Rate
- **WHEN** l'utente crea "Rata divano", uscita di 120 €, mensile, dal 15/02/2027, 12 occorrenze
- **THEN** il sistema genererà al massimo 12 movimenti e mostrerà "rata N di 12"

#### Scenario: Fine e numero di occorrenze insieme
- **WHEN** l'utente indica sia una data di fine sia un numero di occorrenze
- **THEN** il sistema risponde 400

#### Scenario: Dati del movimento non validi
- **WHEN** l'utente crea una ricorrenza di uscita con una categoria di tipo Entrata,
  oppure con importo zero
- **THEN** il sistema risponde 400 come per un movimento normale

#### Scenario: Nome duplicato
- **WHEN** l'utente crea una ricorrenza con lo stesso nome di un'altra dell'abitazione
  (senza distinzione maiuscole/minuscole)
- **THEN** il sistema risponde 409

### Requirement: Calcolo delle date
Il sistema SHALL calcolare ogni occorrenza a partire dalla data di inizio: aggiungendo
settimane, mesi o anni secondo frequenza e intervallo. Se il giorno della data di inizio
non esiste nel mese, l'occorrenza MUST cadere l'ultimo giorno del mese, e il mese
successivo SHALL tornare al giorno originale.

#### Scenario: Fine mese
- **WHEN** una ricorrenza mensile inizia il 31/01/2027
- **THEN** le occorrenze sono 31/01/2027, 28/02/2027, 31/03/2027, 30/04/2027

#### Scenario: Ogni tre mesi
- **WHEN** una ricorrenza mensile con intervallo 3 inizia il 10/01/2027
- **THEN** le occorrenze sono 10/01/2027, 10/04/2027, 10/07/2027

#### Scenario: Annuale dal 29 febbraio
- **WHEN** una ricorrenza annuale inizia il 29/02/2028
- **THEN** l'occorrenza del 2029 cade il 28/02/2029 e quella del 2032 il 29/02/2032

#### Scenario: Settimanale
- **WHEN** una ricorrenza settimanale con intervallo 2 inizia lunedì 04/01/2027
- **THEN** le occorrenze sono 04/01/2027, 18/01/2027, 01/02/2027

### Requirement: Generazione dei movimenti dovuti
Il sistema SHALL registrare, per ogni ricorrenza attiva, un movimento per ogni occorrenza
con data uguale o anteriore a oggi (fuso orario Europe/Rome) non ancora registrata. Ogni
movimento generato MUST avere la data dell'occorrenza, i dati della ricorrenza, come
autore il membro che ha creato la ricorrenza e il collegamento alla ricorrenza.
L'app SHALL richiedere la generazione all'apertura della scheda Movimenti e della scheda
Bollette.

#### Scenario: Prima apertura dopo la scadenza
- **WHEN** l'affitto del 05/02/2027 non è ancora registrato e un membro apre l'app il 07/02/2027
- **THEN** il sistema registra un'uscita di 750 € datata 05/02/2027 collegata a "Affitto"
- **AND** l'app mostra "Registrato 1 movimento ricorrente"

#### Scenario: Più occorrenze arretrate
- **WHEN** nessuno apre l'app dal 01/02/2027 al 20/04/2027
- **THEN** alla prima apertura vengono registrati gli affitti del 05/02, 05/03 e 05/04/2027

#### Scenario: Occorrenza futura
- **WHEN** l'app viene aperta il 04/03/2027
- **THEN** l'affitto del 05/03/2027 non è ancora registrato

#### Scenario: Fine raggiunta
- **WHEN** la "Rata divano" ha già generato le sue 12 occorrenze
- **THEN** il sistema non genera altri movimenti e la ricorrenza risulta conclusa

#### Scenario: Apertura dalla scheda Bollette
- **WHEN** la bolletta di "Internet" del 01/02/2027 è dovuta e un membro apre per prima la
  scheda Bollette
- **THEN** il sistema la registra e l'elenco delle bollette la mostra

### Requirement: Generazione idempotente
Il sistema MUST registrare ogni occorrenza al più una volta, anche quando la generazione
è richiesta più volte o da più membri contemporaneamente. Questo vale anche per le bollette
generate dalle ricorrenze collegate a un'utenza.

#### Scenario: Due membri aprono l'app insieme
- **WHEN** Mario e Anna aprono l'app nello stesso istante e la generazione parte due volte
- **THEN** esiste un solo movimento per l'affitto del 05/02/2027

#### Scenario: Movimento generato eliminato
- **WHEN** l'utente elimina il movimento generato per il 05/02/2027 e riapre l'app
- **THEN** il sistema non lo registra di nuovo

#### Scenario: Bolletta generata due volte
- **WHEN** Mario apre la scheda Movimenti e Anna la scheda Bollette nello stesso istante e la
  bolletta di "Internet" del 01/02/2027 è dovuta
- **THEN** esiste una sola bolletta di "Fibra casa" per quell'occorrenza e, se pagata in
  automatico, un solo movimento

#### Scenario: Bolletta generata eliminata
- **WHEN** l'utente elimina la bolletta generata per il 01/02/2027 e riapre l'app
- **THEN** il sistema non la registra di nuovo

### Requirement: Anagrafiche disattivate
Se la categoria, la modalità, il fornitore o l'utenza di una ricorrenza attiva sono stati
disattivati, il sistema SHALL comunque registrare le occorrenze dovute e MUST segnalare la
situazione nel risultato della generazione. Una nuova ricorrenza MUST NOT usare anagrafiche
disattivate.

#### Scenario: Modalità disattivata
- **WHEN** la modalità di "Affitto" è stata disattivata e un'occorrenza è dovuta
- **THEN** il movimento viene registrato e l'app mostra un avviso che invita a
  aggiornare la ricorrenza

#### Scenario: Nuova ricorrenza con categoria disattivata
- **WHEN** l'utente crea una ricorrenza con una categoria disattivata
- **THEN** il sistema risponde 400

#### Scenario: Fornitore disattivato
- **WHEN** il fornitore di "Palestra" è stato disattivato e un'occorrenza è dovuta
- **THEN** il movimento viene registrato con quel fornitore e l'app mostra un avviso che invita
  ad aggiornare la ricorrenza

### Requirement: Modifica, salto e sospensione
Ogni membro MUST poter modificare, saltare la prossima occorrenza, sospendere, riattivare
ed eliminare una ricorrenza. Le modifiche SHALL valere solo per le occorrenze non ancora
registrate. Una ricorrenza che ha generato movimenti o bollette MUST essere disattivata invece
che cancellata.

#### Scenario: Aumento dell'affitto
- **WHEN** dopo la registrazione di gennaio l'utente cambia l'importo di "Affitto" in 780 €
- **THEN** il movimento di gennaio resta di 750 € e da febbraio i movimenti sono di 780 €

#### Scenario: Salta prossima occorrenza
- **WHEN** l'utente sceglie "Salta" su "Palestra", la cui prossima data è il 01/08/2027
- **THEN** la prossima data diventa il 01/09/2027 e per agosto non viene registrato nulla

#### Scenario: Rata saltata
- **WHEN** l'utente salta una rata della "Rata divano" (12 occorrenze)
- **THEN** le rate registrate restano 12 in tutto, l'ultima un mese più tardi

#### Scenario: Riattivazione con arretrati
- **WHEN** "Palestra" è sospesa da marzo e l'utente la riattiva a giugno scegliendo
  "Riparti da oggi"
- **THEN** non vengono registrati i mesi di sospensione e la prossima data è la prima
  occorrenza da oggi in poi

#### Scenario: Eliminazione di una ricorrenza usata
- **WHEN** l'utente elimina "Affitto", che ha generato movimenti
- **THEN** la ricorrenza è disattivata e i movimenti generati restano

#### Scenario: Eliminazione di una ricorrenza mai usata
- **WHEN** l'utente elimina una ricorrenza che non ha generato movimenti
- **THEN** il sistema la cancella

#### Scenario: Eliminazione di una ricorrenza che ha generato bollette
- **WHEN** l'utente elimina "Internet", che ha generato solo bollette da pagare
- **THEN** la ricorrenza è disattivata e le bollette generate restano

#### Scenario: Collegamento tolto
- **WHEN** dopo la bolletta di febbraio l'utente toglie a "Internet" il collegamento all'utenza
  e indica la categoria "Casa"
- **THEN** la bolletta di febbraio resta e da marzo vengono registrati movimenti semplici

### Requirement: Gestione nell'app
L'app SHALL offrire in Impostazioni la pagina "Movimenti ricorrenti" con nome, importo,
ripetizione in linguaggio naturale, prossima data e stato di ogni ricorrenza, e un modulo
che mostra un'anteprima delle prossime 3 date mentre l'utente compila la ripetizione.

#### Scenario: Anteprima
- **WHEN** l'utente imposta mensile, intervallo 1, dal 31/01/2027
- **THEN** il modulo mostra 31/01/2027, 28/02/2027, 31/03/2027

#### Scenario: Elenco
- **WHEN** l'utente apre "Movimenti ricorrenti"
- **THEN** vede "Affitto · 750,00 € · ogni mese il 5 · prossima 05/03/2027"

### Requirement: Isolamento ricorrenze tra abitazioni
Le ricorrenze MUST essere visibili e modificabili solo dai membri della loro abitazione e
MUST riferire solo anagrafiche della stessa abitazione; la generazione SHALL creare
movimenti solo nell'abitazione della ricorrenza.

#### Scenario: Utente non membro
- **WHEN** un utente chiama `GET /api/v1/abitazioni/{abitazioneId}/ricorrenze` per
  un'abitazione di cui non è membro
- **THEN** il sistema risponde 404

#### Scenario: Ricorrenza di un'altra abitazione
- **WHEN** un membro di "Casa Milano" chiama `POST .../ricorrenze/{id}/salta` nella rotta di
  "Casa Milano" con l'Id di una ricorrenza di "Casa al mare"
- **THEN** il sistema risponde 404 e non modifica nulla

#### Scenario: Categoria di un'altra abitazione
- **WHEN** si crea in "Casa Milano" una ricorrenza con una categoria di "Casa al mare"
- **THEN** il sistema risponde 400 e non salva nulla

#### Scenario: Generazione limitata all'abitazione
- **WHEN** Mario apre "Casa Milano" e "Casa al mare" ha ricorrenze dovute
- **THEN** la generazione richiesta per "Casa Milano" non registra movimenti in "Casa al mare"

### Requirement: Fornitore della ricorrenza
Una ricorrenza di entrata o di uscita non collegata a un'utenza MAY indicare un fornitore
opzionale, con le stesse regole del fornitore di un movimento. Ogni movimento generato MUST
riportare il fornitore della ricorrenza.

#### Scenario: Affitto con fornitore
- **WHEN** l'utente crea "Palestra", uscita di 40 € mensile, con fornitore "FitClub"
- **THEN** ogni movimento generato da "Palestra" riporta il fornitore "FitClub"

#### Scenario: Giroconto ricorrente con fornitore
- **WHEN** l'utente crea un giroconto ricorrente indicando un fornitore
- **THEN** il sistema risponde 400 indicando il campo `fornitoreId`

#### Scenario: Fornitore di un'altra abitazione
- **WHEN** si crea in "Casa Milano" una ricorrenza con un fornitore di "Casa al mare"
- **THEN** il sistema risponde 400 e non salva nulla

### Requirement: Ricorrenza collegata a un'utenza
Una ricorrenza di uscita MAY essere collegata a un'utenza attiva dell'abitazione. Una ricorrenza
collegata MUST NOT indicare categoria né fornitore: le bollette che genera usano la categoria di
sistema "Utenze" e il fornitore dell'utenza. Il collegamento si può aggiungere, cambiare o
togliere e vale solo per le occorrenze non ancora registrate.

#### Scenario: Collegamento di "Internet"
- **WHEN** l'utente crea "Internet", uscita di 29,90 € con "Conto corrente", mensile dal
  01/02/2027, collegata all'utenza "Fibra casa"
- **THEN** il sistema la salva e la ricorrenza riporta `utenzaId` e `utenzaNome` "Fibra casa"

#### Scenario: Entrata o giroconto collegati
- **WHEN** l'utente collega a un'utenza una ricorrenza di entrata o un giroconto
- **THEN** il sistema risponde 400 indicando il campo `utenzaId`

#### Scenario: Categoria o fornitore indicati
- **WHEN** l'utente crea una ricorrenza collegata a un'utenza indicando anche una categoria o un
  fornitore
- **THEN** il sistema risponde 400

#### Scenario: Utenza disattivata
- **WHEN** l'utente collega una nuova ricorrenza a un'utenza disattivata
- **THEN** il sistema risponde 400 indicando il campo `utenzaId`

#### Scenario: Utenza di un'altra abitazione
- **WHEN** si crea in "Casa Milano" una ricorrenza collegata a un'utenza di "Casa al mare"
- **THEN** il sistema risponde 400 e non salva nulla

#### Scenario: Modulo della ricorrenza
- **WHEN** nel modulo di una ricorrenza di uscita l'utente sceglie un'utenza nel campo
  "Collega a utenza"
- **THEN** il modulo nasconde categoria e fornitore e indica se le bollette saranno registrate
  già pagate (utenza con pagamento automatico) o da pagare

#### Scenario: Elenco
- **WHEN** l'utente apre "Movimenti ricorrenti"
- **THEN** "Internet" mostra l'icona delle bollette e "Fibra casa" accanto al nome

### Requirement: Bollette generate dalle ricorrenze collegate
Per ogni occorrenza dovuta di una ricorrenza collegata a un'utenza il sistema SHALL registrare,
al posto del movimento, una bolletta dell'utenza: importo della ricorrenza, scadenza nella data
dell'occorrenza, periodo dalla data dell'occorrenza al giorno prima dell'occorrenza successiva
prevista dalla regola, autore il creatore della ricorrenza e collegamento alla ricorrenza.

#### Scenario: Utenza senza pagamento automatico
- **WHEN** "Internet" è collegata a "Fibra casa", che non ha il pagamento automatico, e un
  membro apre l'app il 03/02/2027
- **THEN** il sistema registra per "Fibra casa" una bolletta di 29,90 € "Da pagare", scadenza
  01/02/2027, periodo 01/02/2027–28/02/2027
- **AND** non registra alcun movimento

#### Scenario: Utenza con pagamento automatico
- **WHEN** "Fibra casa" ha il pagamento automatico e un membro apre l'app il 03/02/2027
- **THEN** il sistema registra la bolletta come "Pagata" con data di pagamento 01/02/2027
- **AND** registra nella stessa transazione il movimento collegato alla bolletta: uscita di
  29,90 € del 01/02/2027 nella categoria "Utenze", con la modalità della ricorrenza, il
  fornitore dell'utenza, la descrizione della bolletta pagata e il collegamento alla ricorrenza

#### Scenario: Pagamento automatico attivato dopo
- **WHEN** l'utente attiva il pagamento automatico su "Fibra casa" il 10/02/2027
- **THEN** la bolletta di febbraio già registrata resta "Da pagare"
- **AND** quella del 01/03/2027 è registrata già pagata

#### Scenario: Ultima occorrenza con data di fine
- **WHEN** una ricorrenza collegata mensile dal 01/01/2027 termina il 31/03/2027
- **THEN** la bolletta di marzo ha periodo 01/03/2027–31/03/2027

#### Scenario: Utenza disattivata nel frattempo
- **WHEN** "Fibra casa" viene disattivata e un'occorrenza di "Internet" è dovuta
- **THEN** il sistema registra comunque la bolletta e l'app mostra un avviso che invita ad
  aggiornare la ricorrenza

#### Scenario: Messaggio all'apertura
- **WHEN** la generazione registra 1 movimento ricorrente e 1 bolletta
- **THEN** l'app mostra "Registrati da ricorrenze: 1 movimento, 1 bolletta"
- **AND** se la generazione registra solo movimenti il messaggio resta quello attuale
  ("Registrato 1 movimento ricorrente")
