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
L'app SHALL richiedere la generazione all'apertura della scheda Movimenti.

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

### Requirement: Generazione idempotente
Il sistema MUST registrare ogni occorrenza al più una volta, anche quando la generazione
è richiesta più volte o da più membri contemporaneamente.

#### Scenario: Due membri aprono l'app insieme
- **WHEN** Mario e Anna aprono l'app nello stesso istante e la generazione parte due volte
- **THEN** esiste un solo movimento per l'affitto del 05/02/2027

#### Scenario: Movimento generato eliminato
- **WHEN** l'utente elimina il movimento generato per il 05/02/2027 e riapre l'app
- **THEN** il sistema non lo registra di nuovo

### Requirement: Anagrafiche disattivate
Se la categoria o la modalità di una ricorrenza attiva è stata disattivata, il sistema
SHALL comunque registrare le occorrenze dovute e MUST segnalare la situazione nel
risultato della generazione. Una nuova ricorrenza MUST NOT usare anagrafiche disattivate.

#### Scenario: Modalità disattivata
- **WHEN** la modalità di "Affitto" è stata disattivata e un'occorrenza è dovuta
- **THEN** il movimento viene registrato e l'app mostra un avviso che invita a
  aggiornare la ricorrenza

#### Scenario: Nuova ricorrenza con categoria disattivata
- **WHEN** l'utente crea una ricorrenza con una categoria disattivata
- **THEN** il sistema risponde 400

### Requirement: Modifica, salto e sospensione
Ogni membro MUST poter modificare, saltare la prossima occorrenza, sospendere, riattivare
ed eliminare una ricorrenza. Le modifiche SHALL valere solo per le occorrenze non ancora
registrate. Una ricorrenza che ha generato movimenti MUST essere disattivata invece che
cancellata.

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
