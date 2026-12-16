# Spec Delta

## ADDED Requirements

### Requirement: Ricerca testuale nei campi di scelta
I campi che scelgono una voce di anagrafica SHALL aprire un elenco con una casella di ricerca che, mentre l'utente scrive, mostra solo le voci il cui testo contiene quello cercato, senza distinguere maiuscole e accenti e ignorando gli spazi iniziali e finali. Con la casella vuota SHALL mostrare tutte le voci, nell'ordine abituale.

#### Scenario: Ricerca per parte del nome
- **WHEN** nel campo Fornitore di un movimento, con i fornitori "Enel", "Esselunga" e "Conad", l'utente scrive "sel"
- **THEN** tra i fornitori l'elenco mostra solo "Esselunga"

#### Scenario: Maiuscole, accenti e spazi
- **WHEN** esiste la categoria "Caffè e bar" e l'utente cerca " CAFFE "
- **THEN** "Caffè e bar" compare tra i risultati

#### Scenario: Ricerca svuotata
- **WHEN** l'utente cancella il testo cercato
- **THEN** l'elenco torna a mostrare tutte le voci

#### Scenario: Nessun risultato
- **WHEN** nessuna voce contiene il testo cercato
- **THEN** l'elenco mostra «Nessuna voce corrisponde alla ricerca»

#### Scenario: Riapertura del campo
- **WHEN** l'utente riapre un campo in cui aveva già cercato
- **THEN** la casella di ricerca è vuota e sono proposte tutte le voci

#### Scenario: Solo voci dell'abitazione corrente
- **WHEN** l'utente è membro di due abitazioni e cerca un fornitore che esiste solo nell'altra
- **THEN** il fornitore non compare tra i risultati

### Requirement: Scelta dall'elenco con ricerca
Toccando una voce l'elenco SHALL chiudersi e il campo SHALL assumere quel valore, con gli stessi effetti sul modulo o sul filtro di una scelta fatta senza cercare. La voce già scelta SHALL essere riconoscibile nell'elenco. Chiudendo senza scegliere il campo SHALL restare invariato.

#### Scenario: Voce trovata e scelta
- **WHEN** nel modulo di un nuovo movimento l'utente cerca "alim" e tocca la categoria "Spesa alimentare", che ha Bancomat come modalità abituale
- **THEN** l'elenco si chiude, la categoria è "Spesa alimentare" e la modalità proposta è Bancomat

#### Scenario: Chiusura senza scelta
- **WHEN** l'utente scrive un testo nella ricerca e poi annulla
- **THEN** il campo mantiene il valore che aveva prima

#### Scenario: Voce già scelta
- **WHEN** il campo Fornitore vale "Enel" e l'utente lo apre
- **THEN** "Enel" è indicata come voce scelta

#### Scenario: Campo in sola lettura
- **WHEN** il movimento è in sola lettura e l'utente tocca il campo Categoria
- **THEN** l'elenco non si apre

### Requirement: Campi con ricerca
La ricerca SHALL essere presente in tutti i campi che scelgono Categoria, Fornitore, Modalità di pagamento, Conto, Categoria utenza o Utenza, sia nei moduli sia nei filtri e nelle impostazioni. Non SHALL comparire nei campi con valori fissi, in quelli che scelgono utenti/membri e nel selettore dell'abitazione.

#### Scenario: Filtro dei movimenti
- **WHEN** nei filtri dei movimenti l'utente apre Fornitore, cerca "ene", sceglie "Enel" e applica
- **THEN** l'elenco mostra solo i movimenti di "Enel"

#### Scenario: Filtro delle bollette
- **WHEN** l'utente apre il filtro «Utenza» dell'elenco bollette
- **THEN** può cercare un'utenza per nome e non è presente l'opzione «+ Nuovo…»

#### Scenario: Campo con valori fissi
- **WHEN** l'utente apre il campo «Frequenza» di una ricorrenza o «Titolare» di una modalità
- **THEN** non è presente la casella di ricerca

### Requirement: Creazione in linea durante la ricerca
Nei campi che offrono «+ Nuovo…» l'opzione SHALL restare visibile e utilizzabile qualunque sia il testo cercato, anche quando nessuna voce corrisponde.

#### Scenario: Voce inesistente creata dopo la ricerca
- **WHEN** l'utente cerca "Idraulico" nel campo Fornitore, non ottiene risultati, sceglie «+ Nuovo…» e salva "Idraulico Bianchi"
- **THEN** "Idraulico Bianchi" è selezionato nel campo e gli altri campi del modulo mantengono i valori inseriti

### Requirement: Ricerca disponibile offline
Senza connessione la ricerca SHALL funzionare sulle voci già in cache.

#### Scenario: Ricerca offline
- **WHEN** il dispositivo è offline, le anagrafiche sono in cache e l'utente cerca "alim" nel campo Categoria di un nuovo movimento
- **THEN** "Spesa alimentare" compare tra i risultati ed è selezionabile

### Requirement: Elenco utilizzabile da tastiera e su schermo tattile
L'elenco con ricerca SHALL essere apribile, filtrabile e selezionabile con la sola tastiera. Sui dispositivi tattili la tastiera a schermo non SHALL aprirsi finché l'utente non tocca la casella di ricerca, così che l'elenco resti visibile per intero.

#### Scenario: Uso da tastiera
- **WHEN** su un computer l'utente apre il campo con Invio e scrive "esse"
- **THEN** il testo finisce nella casella di ricerca e "Esselunga" è raggiungibile e selezionabile da tastiera

#### Scenario: Apertura dal telefono
- **WHEN** l'utente tocca il campo Fornitore dal telefono
- **THEN** l'elenco si apre senza tastiera a schermo
