# categorie Specification

## Purpose
Classificare entrate e uscite dell'abitazione con categorie configurabili (tipo, icona, colore, ordine), fornire un insieme iniziale pronto all'uso, preservare lo storico disattivando invece di cancellare, e associare a ogni categoria una modalità di pagamento abituale e soglie di spesa.

## Requirements

### Requirement: Gestione categorie
Ogni membro dell'abitazione MUST poter creare, modificare e consultare le categorie dell'abitazione.
Ogni categoria ha nome, tipo (Entrata o Uscita), icona e colore opzionali,
ordine di visualizzazione.

#### Scenario: Creazione categoria
- **WHEN** l'utente crea la categoria "Spesa alimentare" di tipo Uscita
- **THEN** il sistema la salva con un `Id` numerico generato e `Attiva = true`
- **AND** la categoria compare nell'elenco delle categorie di uscita

#### Scenario: Nome duplicato
- **WHEN** l'utente crea una categoria con lo stesso nome e tipo di una categoria esistente dell'abitazione
  (confronto senza distinzione maiuscole/minuscole)
- **THEN** il sistema rifiuta l'operazione con 409 e un messaggio chiaro

#### Scenario: Stesso nome con tipo diverso
- **WHEN** esiste "Rimborsi" di tipo Uscita e l'utente crea "Rimborsi" di tipo Entrata
- **THEN** il sistema accetta la creazione

### Requirement: Tipo categoria immutabile se usata
Il sistema SHALL impedire il cambio di tipo di una categoria già usata da almeno un movimento.

#### Scenario: Cambio tipo di categoria usata
- **WHEN** l'utente cambia il tipo di una categoria con movimenti associati
- **THEN** il sistema risponde 409 e il tipo resta invariato

### Requirement: Disattivazione invece di cancellazione
Il sistema MUST disattivare, e non cancellare, una categoria usata da movimenti o indicata come
categoria debiti o crediti nelle impostazioni dare/avere dell'abitazione.
Una categoria mai usata MAY essere cancellata fisicamente.

#### Scenario: Eliminazione di categoria usata
- **WHEN** l'utente elimina una categoria con movimenti associati
- **THEN** il sistema imposta `Attiva = false`
- **AND** la categoria non è più proposta nei nuovi movimenti
- **AND** i movimenti esistenti continuano a mostrarla

#### Scenario: Eliminazione di categoria mai usata
- **WHEN** l'utente elimina una categoria senza movimenti
- **THEN** il sistema la cancella

#### Scenario: Eliminazione di categoria delle impostazioni dare/avere
- **WHEN** l'utente elimina "Prestiti", senza movimenti ma indicata come categoria debiti nelle impostazioni dare/avere
- **THEN** il sistema imposta `Attiva = false` invece di cancellarla
- **AND** le impostazioni dare/avere continuano a indicarla, segnalata come disattivata

### Requirement: Categorie iniziali
Alla creazione di un'abitazione il sistema SHALL creare un insieme di categorie predefinite modificabili.

#### Scenario: Nuova abitazione
- **WHEN** viene creata un'abitazione (anche "Casa mia" al primo accesso)
- **THEN** il sistema crea almeno: Entrate → Stipendio, Rimborsi utenze, Altre entrate;
  Uscite → Spesa alimentare, Casa, Utenze, Trasporti, Salute, Svago, Altre uscite
- **AND** "Utenze" e "Rimborsi utenze" sono marcate come categorie di sistema per le bollette

#### Scenario: Categoria di sistema
- **WHEN** l'utente prova a eliminare o cambiare tipo a una categoria di sistema
- **THEN** il sistema risponde 409; il nome resta invece modificabile

### Requirement: Isolamento categorie tra abitazioni
Il sistema MUST rendere le categorie visibili e modificabili solo dai membri dell'abitazione a cui appartengono.

#### Scenario: Categoria di un'altra abitazione
- **WHEN** un membro di "Casa Milano" chiama `GET /api/v1/abitazioni/{idCasaMilano}/categorie/{id}`
  con l'Id di una categoria di "Casa al mare"
- **THEN** il sistema risponde 404

#### Scenario: Categorie condivise tra membri
- **WHEN** Anna crea una categoria in "Casa Milano"
- **THEN** Mario, membro di "Casa Milano", la vede e può usarla

### Requirement: Modalità di pagamento abituale della categoria
Ogni membro MUST poter indicare per una categoria, di entrata o di uscita, una modalità di
pagamento abituale opzionale, scelta tra le modalità attive dell'abitazione. La categoria
restituisce Id e nome della modalità abituale. Una modalità disattivata già associata resta
accettata in modifica, ma non si può associare ex novo.

#### Scenario: Associazione modalità
- **WHEN** l'utente imposta "Bancomat" come modalità abituale di "Spesa alimentare"
- **THEN** il sistema salva l'associazione e la categoria riporta `modalitaPagamentoId` e
  `modalitaPagamentoNome` "Bancomat"

#### Scenario: Rimozione modalità
- **WHEN** l'utente salva la categoria senza modalità abituale
- **THEN** la categoria non ha più una modalità abituale

#### Scenario: Modalità disattivata
- **WHEN** l'utente associa a una categoria una modalità disattivata non già associata
- **THEN** il sistema risponde 400 indicando il campo `modalitaPagamentoId`

#### Scenario: Modalità di un'altra abitazione
- **WHEN** l'utente associa a una categoria di "Casa Milano" l'Id di una modalità di "Casa al mare"
- **THEN** il sistema risponde 400 e non salva nulla

#### Scenario: Categoria di sistema
- **WHEN** l'utente imposta una modalità abituale per la categoria di sistema "Utenze"
- **THEN** il sistema la accetta, come per nome, icona e colore

### Requirement: Soglie nel modulo della categoria
Il modulo di una categoria di uscita SHALL permettere di aggiungere, modificare e togliere
fino a 4 soglie di spesa (periodo, importo, percentuale di avviso); per le categorie di
entrata la sezione soglie MUST NOT essere mostrata.

#### Scenario: Aggiunta soglia
- **WHEN** l'utente apre "Spesa alimentare" e tocca "Aggiungi soglia"
- **THEN** compare una nuova soglia Mensile con avviso 80% e importo da inserire

#### Scenario: Limite raggiunto
- **WHEN** la categoria ha già 4 soglie
- **THEN** il comando "Aggiungi soglia" non è disponibile

#### Scenario: Categoria di entrata
- **WHEN** l'utente apre il modulo di "Stipendio" di tipo Entrata
- **THEN** il modulo non mostra la sezione soglie

### Requirement: Fornitore abituale della categoria
Ogni membro MUST poter indicare per una categoria, di entrata o di uscita, un fornitore abituale
opzionale, scelto tra i fornitori attivi dell'abitazione. La categoria restituisce Id e nome del
fornitore abituale. Un fornitore disattivato già associato resta accettato in modifica, ma non si
può associare ex novo.

#### Scenario: Associazione fornitore
- **WHEN** l'utente imposta "Esselunga" come fornitore abituale di "Spesa alimentare"
- **THEN** il sistema salva l'associazione e la categoria riporta `fornitoreId` e
  `fornitoreNome` "Esselunga"

#### Scenario: Rimozione fornitore
- **WHEN** l'utente salva la categoria senza fornitore abituale
- **THEN** la categoria non ha più un fornitore abituale

#### Scenario: Fornitore disattivato
- **WHEN** l'utente associa a una categoria un fornitore disattivato non già associato
- **THEN** il sistema risponde 400 indicando il campo `fornitoreId`

#### Scenario: Fornitore disattivato già associato
- **WHEN** l'utente modifica il colore di "Spesa alimentare", il cui fornitore abituale
  "Esselunga" è stato disattivato, senza cambiare fornitore
- **THEN** il sistema salva la modifica e mantiene "Esselunga"

#### Scenario: Fornitore di un'altra abitazione
- **WHEN** l'utente associa a una categoria di "Casa Milano" l'Id di un fornitore di "Casa al mare"
- **THEN** il sistema risponde 400 e non salva nulla

#### Scenario: Categoria di sistema
- **WHEN** l'utente imposta un fornitore abituale per la categoria di sistema "Utenze"
- **THEN** il sistema la accetta, come per la modalità abituale

#### Scenario: Modulo della categoria
- **WHEN** l'utente apre il modulo di una categoria
- **THEN** sotto la modalità abituale trova il campo "Fornitore abituale" con i fornitori attivi
  e l'opzione "Nessuno"

### Requirement: Importo nascosto nell'elenco
Ogni membro MUST poter indicare per una categoria, di entrata o di uscita, se l'importo dei suoi
movimenti va nascosto nell'elenco dei movimenti ("Nascondi importo"). Il valore predefinito è
falso, anche per le categorie esistenti e per quelle di sistema. La categoria SHALL restituire il
valore impostato, e la richiesta che lo omette SHALL salvarlo come falso.

#### Scenario: Attivazione
- **WHEN** l'utente attiva "Nascondi importo" sulla categoria di entrata "Stipendio"
- **THEN** il sistema salva la categoria e la restituisce con `importoNascosto` vero

#### Scenario: Disattivazione
- **WHEN** l'utente salva "Stipendio" con "Nascondi importo" spento
- **THEN** la categoria è restituita con `importoNascosto` falso

#### Scenario: Categorie esistenti
- **WHEN** l'aggiornamento viene installato su un'abitazione con categorie già create
- **THEN** tutte le categorie hanno `importoNascosto` falso

#### Scenario: Richiesta senza il campo
- **WHEN** un client crea una categoria senza indicare `importoNascosto`
- **THEN** il sistema la salva con `importoNascosto` falso

#### Scenario: Categoria di sistema
- **WHEN** l'utente attiva "Nascondi importo" sulla categoria di sistema "Utenze"
- **THEN** il sistema la accetta, come per la modalità e il fornitore abituali

#### Scenario: Modulo della categoria
- **WHEN** l'utente apre il modulo di una categoria
- **THEN** trova l'interruttore "Nascondi importo nell'elenco movimenti", acceso o spento secondo
  la categoria

#### Scenario: Categoria di un'altra abitazione
- **WHEN** un utente che non è membro di "Casa al mare" prova a modificare "Nascondi importo" su una
  categoria di "Casa al mare"
- **THEN** il sistema risponde 404 e non salva nulla
