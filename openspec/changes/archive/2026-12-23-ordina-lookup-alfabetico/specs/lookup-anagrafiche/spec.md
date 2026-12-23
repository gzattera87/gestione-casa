## ADDED Requirements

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

## MODIFIED Requirements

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
