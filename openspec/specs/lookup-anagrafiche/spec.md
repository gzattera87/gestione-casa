# lookup-anagrafiche Specification

## Purpose

TBD - created by archiving change add-feature-lookups. Update Purpose after archive.

## Requirements

### Requirement: Creazione in linea di una voce di anagrafica
Ogni campo di scelta che propone voci di anagrafica (Fornitore, Categoria, Modalità di pagamento) SHALL offrire l'opzione «+ Nuovo…» che apre la modale di creazione della relativa anagrafica senza chiudere né azzerare il modulo in corso.

#### Scenario: Nuova voce creata e selezionata
- **WHEN** l'utente, nel modulo di un movimento, sceglie «+ Nuovo…» nel campo Fornitore e salva un nuovo fornitore
- **THEN** la modale di creazione si chiude, il nuovo fornitore compare nell'elenco del campo ed è selezionato, e gli altri campi del movimento mantengono i valori inseriti

#### Scenario: Creazione annullata
- **WHEN** l'utente sceglie «+ Nuovo…» e poi annulla la modale
- **THEN** il campo riprende il valore che aveva prima e nessuna anagrafica viene creata

#### Scenario: Errore di salvataggio
- **WHEN** il salvataggio della nuova voce fallisce (es. nome duplicato)
- **THEN** l'errore è mostrato nella modale di creazione, che resta aperta, e il modulo sottostante non cambia

### Requirement: Copertura dei lookup di anagrafica
L'opzione di creazione in linea SHALL essere presente in tutti i moduli che scelgono una anagrafica: movimento (categoria, modalità, fornitore, modalità di destinazione del giroconto), pagamento (modalità), ricorrenza (categoria, fornitore, modalità), categoria (modalità e fornitore abituali), utenza (categoria utenza, fornitore, modalità) e modalità di pagamento (conto). I campi Utenza non SHALL offrire la creazione in linea. Non SHALL comparire nei campi che scelgono utenti/membri né nei filtri degli elenchi.

#### Scenario: Campo utenti senza creazione
- **WHEN** l'utente apre il campo «Pagato da» o «Titolare»
- **THEN** non è presente l'opzione «+ Nuovo…»

#### Scenario: Filtro senza creazione
- **WHEN** l'utente apre il filtro «Utenza» dell'elenco bollette
- **THEN** non è presente l'opzione «+ Nuovo…»

#### Scenario: Nuovo conto dalla modalità
- **WHEN** nella modale di una modalità di pagamento l'utente sceglie «+ Nuovo…» nel campo Conto e salva "Conto deposito"
- **THEN** "Conto deposito" è selezionato nel campo Conto e gli altri campi della modalità mantengono i valori inseriti

#### Scenario: Campo intestatari senza creazione
- **WHEN** l'utente apre il campo «Intestatari» della modale di un conto
- **THEN** non è presente l'opzione «+ Nuovo…»

#### Scenario: Nuova categoria dall'utenza
- **WHEN** nella modale di un'utenza l'utente sceglie «+ Nuovo…» nel campo Categoria e salva "Servizi"
- **THEN** "Servizi" è selezionata e gli altri campi dell'utenza mantengono i valori inseriti

### Requirement: Nuova voce valida per il modulo corrente
La voce creata in linea SHALL appartenere all'abitazione corrente ed essere attiva, così da risultare subito proponibile e selezionabile nel campo da cui è stata creata e in quelli dello stesso tipo nello stesso modulo.

#### Scenario: Più campi dello stesso tipo
- **WHEN** nel modulo di un giroconto l'utente crea una nuova modalità dal campo «Da»
- **THEN** la nuova modalità è selezionata in «Da» e compare anche tra le opzioni di «A»

### Requirement: Creazione non disponibile offline
Senza connessione la scelta di «+ Nuovo…» SHALL non aprire la modale e mostrare «Serve la connessione», perché la creazione di anagrafiche richiede il server.

#### Scenario: Offline
- **WHEN** il dispositivo è offline e l'utente apre un campo di lookup
- **THEN** scegliendo «+ Nuovo…» compare «Serve la connessione», il campo resta invariato e le voci già in cache restano selezionabili

### Requirement: Ricerca testuale nei campi di scelta
I campi che scelgono una voce di anagrafica SHALL aprire un elenco con una casella di ricerca che, mentre l'utente scrive, mostra solo le voci il cui testo contiene quello cercato, senza distinguere maiuscole e accenti e ignorando gli spazi iniziali e finali. Con la casella vuota SHALL mostrare tutte le voci, in ordine alfabetico.

#### Scenario: Ricerca per parte del nome
- **WHEN** nel campo Fornitore di un movimento, con i fornitori "Enel", "Esselunga" e "Conad", l'utente scrive "sel"
- **THEN** tra i fornitori l'elenco mostra solo "Esselunga"

#### Scenario: Maiuscole, accenti e spazi
- **WHEN** esiste la categoria "Caffè e bar" e l'utente cerca " CAFFE "
- **THEN** "Caffè e bar" compare tra i risultati

#### Scenario: Ricerca svuotata
- **WHEN** l'utente cancella il testo cercato
- **THEN** l'elenco torna a mostrare tutte le voci, in ordine alfabetico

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

### Requirement: Ordine alfabetico delle voci nei campi di scelta
Nei campi che scelgono una voce di anagrafica le voci SHALL comparire in ordine alfabetico del testo mostrato, senza distinguere maiuscole e accenti, qualunque sia l'anagrafica e l'ordine manuale impostato. L'ordine SHALL valere sia con la casella di ricerca vuota sia per i risultati di una ricerca, e anche offline sulle voci in cache.

#### Scenario: Categorie con ordine manuale
- **WHEN** l'utente ha ordinato a mano le categorie come "Spesa alimentare", "Casa", "Bollette" e apre il campo Categoria di un nuovo movimento
- **THEN** l'elenco mostra "Bollette", "Casa", "Spesa alimentare" in quest'ordine

#### Scenario: Maiuscole e accenti
- **WHEN** esistono i fornitori "enel", "Èdison" e "Conad"
- **THEN** il campo Fornitore li mostra nell'ordine "Conad", "Èdison", "enel"

#### Scenario: Risultati di una ricerca
- **WHEN** nel campo Modalità esistono "Carta Mario", "Bancomat Anna" e "Carta Anna" e l'utente cerca "an"
- **THEN** l'elenco mostra "Bancomat Anna", "Carta Anna" in quest'ordine

#### Scenario: Voci disattivate o con suffisso
- **WHEN** nel filtro Fornitore dei movimenti esistono "Enel" e "Acea (disattivato)"
- **THEN** l'elenco mostra "Acea (disattivato)" prima di "Enel"

#### Scenario: Offline
- **WHEN** il dispositivo è offline e l'utente apre il campo Categoria con le categorie in cache
- **THEN** le categorie sono in ordine alfabetico

#### Scenario: Solo voci dell'abitazione corrente
- **WHEN** l'utente è membro di due abitazioni e apre il campo Fornitore nell'abitazione "Casa al mare"
- **THEN** l'elenco ordinato contiene solo i fornitori di "Casa al mare"

### Requirement: Posizione delle voci speciali
Le voci che non rappresentano un'anagrafica («Nessuna», «Nessuno», «Tutte», «Tutti», «Tutte le utenze») SHALL restare in cima all'elenco, prima delle voci ordinate, e «+ Nuovo…» SHALL restare in fondo.

#### Scenario: Filtro con «Tutte»
- **WHEN** l'utente apre il filtro Categoria dei movimenti
- **THEN** la prima voce è «Tutte», seguita dalle categorie in ordine alfabetico

#### Scenario: Campo facoltativo con «+ Nuovo…»
- **WHEN** l'utente apre il campo Fornitore di un movimento
- **THEN** l'elenco mostra «Nessuno» in cima, i fornitori in ordine alfabetico e «+ Nuovo…» in fondo

### Requirement: Voce creata in linea al suo posto
Una voce creata con «+ Nuovo…» SHALL comparire nei campi di scelta del modulo nella sua posizione alfabetica.

#### Scenario: Nuova modalità nel giroconto
- **WHEN** con le modalità "Bancomat" e "Contanti" l'utente crea in linea "Carta Anna" dal campo «Da» e poi apre il campo «A»
- **THEN** il campo «A» mostra "Bancomat", "Carta Anna", "Contanti" in quest'ordine
