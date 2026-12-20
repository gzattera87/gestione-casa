# movimenti Specification

## Purpose
Registrare entrate, uscite e giroconti dell'abitazione con categoria, modalità di pagamento e autore, consultarli mese per mese con i relativi totali e inserirli rapidamente, mantenendoli isolati tra abitazioni diverse.

## Requirements

### Requirement: Registrazione di entrate e uscite
Ogni membro dell'abitazione MUST poter registrare un movimento indicando tipo (Entrata o Uscita),
data, importo positivo, categoria dello stesso tipo, modalità di pagamento e
descrizione opzionale.

#### Scenario: Registrazione uscita
- **WHEN** l'utente registra un'uscita di 45,30 € in "Spesa alimentare" con "Satispay" in data 10/01/2027
- **THEN** il sistema salva il movimento con un `Id` numerico generato e l'utente che l'ha registrato
- **AND** il movimento compare nell'elenco di gennaio 2027

#### Scenario: Importo non valido
- **WHEN** l'utente inserisce un importo pari a zero, negativo o con più di due decimali
- **THEN** il sistema risponde 400 indicando il campo `importo`

#### Scenario: Categoria di tipo diverso
- **WHEN** l'utente registra un'uscita con una categoria di tipo Entrata
- **THEN** il sistema risponde 400

#### Scenario: Anagrafica disattivata
- **WHEN** l'utente registra un movimento con una categoria o modalità disattivata
- **THEN** il sistema risponde 400

### Requirement: Giroconto tra modalità di pagamento
L'utente MUST poter registrare un giroconto che sposta un importo da una modalità
di origine a una di destinazione diversa, senza categoria. I giroconti non SHALL
essere conteggiati né come entrate né come uscite.

#### Scenario: Prelievo contanti
- **WHEN** l'utente registra un giroconto di 100,00 € da "Conto corrente" a "Contanti"
- **THEN** il saldo di "Conto corrente" diminuisce di 100,00 €
- **AND** il saldo di "Contanti" aumenta di 100,00 €
- **AND** i totali di entrate e uscite del mese non cambiano

#### Scenario: Origine uguale a destinazione
- **WHEN** l'utente registra un giroconto con origine e destinazione uguali
- **THEN** il sistema risponde 400

### Requirement: Modifica ed eliminazione
Ogni membro MUST poter modificare o eliminare i movimenti dell'abitazione, anche registrati da altri membri,
tranne le entrate di altri secondo la capability `visibilita-entrate`, per cui il sistema risponde 404.

#### Scenario: Modifica importo
- **WHEN** l'utente modifica l'importo di un movimento da 45,30 € a 47,30 €
- **THEN** il sistema salva il nuovo importo e aggiorna `ModificatoIl`

#### Scenario: Eliminazione
- **WHEN** l'utente elimina un movimento e conferma
- **THEN** il sistema lo cancella e i totali non lo includono più

#### Scenario: Uscita registrata da un altro membro
- **WHEN** Anna modifica l'importo di un'uscita registrata da Mario con "Bancomat Mario"
- **THEN** il sistema salva la modifica

#### Scenario: Entrata di un altro membro
- **WHEN** Anna prova a modificare o eliminare lo "Stipendio" di Mario, registrato su "Conto Mario"
- **THEN** il sistema risponde 404 e il movimento non cambia

### Requirement: Elenco mensile con totali
Il sistema SHALL restituire i movimenti di un mese, ordinati per data decrescente,
con il totale entrate, il totale uscite e il saldo del mese. Elenco e totali MUST escludere
le entrate di altri del membro che consulta.

#### Scenario: Consultazione mese
- **WHEN** l'utente apre la scheda Movimenti su gennaio 2027
- **THEN** vede i movimenti di gennaio raggruppati per giorno
- **AND** vede totale entrate, totale uscite e differenza

#### Scenario: Filtri
- **WHEN** l'utente filtra per modalità "Satispay" e testo "pizza"
- **THEN** vede solo i movimenti con quella modalità la cui descrizione contiene "pizza"
  (ricerca senza distinzione maiuscole/minuscole)
- **AND** i totali si riferiscono ai soli movimenti filtrati

#### Scenario: Entrate di altri escluse
- **WHEN** a gennaio 2027 ci sono lo "Stipendio" di Mario di 2.100 € su "Conto Mario", un'entrata condivisa di 150 €
  e un'uscita di 300 €, e Anna apre i movimenti di gennaio
- **THEN** Anna vede l'entrata condivisa e l'uscita, ma non lo "Stipendio" di Mario
- **AND** il totale entrate di Anna è 150 € e il saldo è −150 €

#### Scenario: Filtro per membro sulle entrate di altri
- **WHEN** Anna filtra i movimenti di gennaio per "Registrati da Mario"
- **THEN** vede le uscite e le entrate condivise registrate da Mario, ma non le sue entrate personali

### Requirement: Inserimento rapido
L'app SHALL proporre data odierna e modalità predefinita nel modulo di nuovo
movimento, con tipo Uscita preselezionato. Scegliendo una categoria con una modalità
abituale attiva, l'app SHALL proporre quella modalità, salvo che l'utente abbia già
scelto la modalità a mano. Allo stesso modo, scegliendo una categoria con un fornitore
abituale attivo, l'app SHALL proporre quel fornitore, salvo che l'utente abbia già scelto
il fornitore a mano.

#### Scenario: Apertura modulo
- **WHEN** l'utente tocca il pulsante "+"
- **THEN** il modulo ha tipo Uscita, data di oggi, modalità predefinita, nessun fornitore e il
  focus sull'importo

#### Scenario: Modalità proposta dalla categoria
- **WHEN** nel nuovo movimento l'utente sceglie "Spesa alimentare", che ha "Bancomat" come
  modalità abituale
- **THEN** la modalità diventa "Bancomat"

#### Scenario: Cambio categoria
- **WHEN** l'utente sceglie poi "Svago", che non ha modalità abituale
- **THEN** la modalità torna la predefinita dell'abitazione

#### Scenario: Scelta manuale prevale
- **WHEN** l'utente ha già scelto "Contanti" e poi sceglie "Spesa alimentare"
- **THEN** la modalità resta "Contanti"

#### Scenario: Modifica di un movimento esistente
- **WHEN** l'utente cambia la categoria di un movimento già registrato
- **THEN** la modalità e il fornitore del movimento non cambiano

#### Scenario: Modalità abituale disattivata
- **WHEN** la modalità abituale della categoria scelta è disattivata
- **THEN** l'app propone la predefinita dell'abitazione

#### Scenario: Fornitore proposto dalla categoria
- **WHEN** nel nuovo movimento l'utente sceglie "Spesa alimentare", che ha "Esselunga" come
  fornitore abituale
- **THEN** il fornitore diventa "Esselunga"

#### Scenario: Cambio categoria senza fornitore abituale
- **WHEN** l'utente sceglie poi "Svago", che non ha fornitore abituale
- **THEN** il fornitore torna vuoto

#### Scenario: Fornitore scelto a mano
- **WHEN** l'utente ha già scelto "Lidl" e poi sceglie "Spesa alimentare"
- **THEN** il fornitore resta "Lidl"

#### Scenario: Fornitore abituale disattivato
- **WHEN** il fornitore abituale della categoria scelta è disattivato
- **THEN** l'app non propone alcun fornitore

#### Scenario: Giroconto
- **WHEN** l'utente passa il tipo a Giroconto
- **THEN** il modulo nasconde il campo fornitore e il movimento viene salvato senza fornitore

### Requirement: Isolamento movimenti tra abitazioni
Il sistema MUST rendere i movimenti visibili e modificabili solo dai membri
dell'abitazione, e MUST rifiutare riferimenti a categorie o modalità di altre abitazioni.

#### Scenario: Riferimento a modalità di un'altra abitazione
- **WHEN** si registra in "Casa Milano" un movimento con l'Id di una modalità di "Casa al mare"
- **THEN** il sistema risponde 400 e non salva nulla

#### Scenario: Lettura movimento di un'altra abitazione
- **WHEN** un utente chiama `GET /api/v1/abitazioni/{abitazioneId}/movimenti/{id}` con l'Id
  di un movimento di un'altra abitazione
- **THEN** il sistema risponde 404

### Requirement: Chi ha registrato il movimento
Il sistema SHALL mostrare per ogni movimento il membro che lo ha registrato e
SHALL consentire di filtrare l'elenco per membro.

#### Scenario: Filtro per membro
- **WHEN** Mario filtra i movimenti di gennaio per "Registrati da Anna"
- **THEN** vede solo i movimenti inseriti da Anna e i relativi totali

### Requirement: Movimenti generati da una ricorrenza
Il sistema SHALL indicare per ogni movimento se è stato generato da una ricorrenza, con il
nome della ricorrenza. Un movimento generato MUST restare modificabile ed eliminabile come
gli altri movimenti, senza effetti sulla ricorrenza.

#### Scenario: Icona nell'elenco
- **WHEN** l'utente apre i movimenti di febbraio 2027 e c'è l'affitto generato da "Affitto"
- **THEN** il movimento mostra l'icona della ripetizione e, nel dettaglio, "Da ricorrenza: Affitto"

#### Scenario: Modifica di un movimento generato
- **WHEN** l'utente cambia l'importo del movimento di febbraio da 750 € a 760 €
- **THEN** il movimento vale 760 € e la ricorrenza "Affitto" resta a 750 €

#### Scenario: Movimento generato di un'altra abitazione
- **WHEN** un utente chiama `GET /api/v1/abitazioni/{abitazioneId}/movimenti/{id}` con l'Id
  di un movimento generato in un'altra abitazione
- **THEN** il sistema risponde 404

### Requirement: Fornitore del movimento
Un'entrata o un'uscita MAY indicare un fornitore opzionale, scelto tra i fornitori attivi
dell'abitazione; un giroconto MUST NOT indicarlo. Un fornitore disattivato già indicato resta
accettato in modifica. Il movimento restituisce Id e nome del fornitore.

#### Scenario: Uscita con fornitore
- **WHEN** l'utente registra un'uscita di 45,30 € in "Spesa alimentare" da "Esselunga"
- **THEN** il sistema salva il movimento con `fornitoreId` e `fornitoreNome` "Esselunga"

#### Scenario: Uscita senza fornitore
- **WHEN** l'utente registra un'uscita senza indicare il fornitore
- **THEN** il sistema la accetta come prima

#### Scenario: Giroconto con fornitore
- **WHEN** l'utente registra un giroconto indicando un fornitore
- **THEN** il sistema risponde 400 indicando il campo `fornitoreId`

#### Scenario: Fornitore disattivato
- **WHEN** l'utente registra un nuovo movimento con un fornitore disattivato
- **THEN** il sistema risponde 400 indicando il campo `fornitoreId`

#### Scenario: Modifica con fornitore disattivato già indicato
- **WHEN** l'utente corregge l'importo di un movimento il cui fornitore è stato disattivato
- **THEN** il sistema salva la modifica e il fornitore resta indicato

#### Scenario: Fornitore di un'altra abitazione
- **WHEN** si registra in "Casa Milano" un movimento con l'Id di un fornitore di "Casa al mare"
- **THEN** il sistema risponde 400 e non salva nulla

#### Scenario: Movimento registrato offline
- **WHEN** l'utente registra offline un'uscita da "Esselunga" e la connessione torna
- **THEN** il movimento inviato al server riporta il fornitore "Esselunga"

### Requirement: Fornitore nell'elenco e filtro per fornitore
L'app SHALL mostrare nell'elenco e nel dettaglio dei movimenti il nome del fornitore, se
presente. Il sistema SHALL consentire di filtrare i movimenti del mese per fornitore, con i
totali riferiti ai soli movimenti filtrati.

#### Scenario: Elenco con fornitore
- **WHEN** l'utente apre i movimenti di gennaio 2027
- **THEN** l'uscita di 45,30 € mostra "Spesa alimentare · Esselunga"

#### Scenario: Filtro per fornitore
- **WHEN** l'utente filtra i movimenti di gennaio 2027 per fornitore "Esselunga"
- **THEN** vede solo i movimenti con quel fornitore
- **AND** i totali si riferiscono ai soli movimenti filtrati

#### Scenario: Filtro con fornitore di un'altra abitazione
- **WHEN** un membro di "Casa Milano" chiede i movimenti filtrando con l'Id di un fornitore di
  "Casa al mare"
- **THEN** il sistema non restituisce alcun movimento

### Requirement: Importo nascosto del movimento
Il sistema SHALL indicare per ogni movimento restituito se il suo importo va nascosto
nell'elenco (`importoNascosto`). Il valore è vero se la categoria del movimento ha "Nascondi
importo", e falso per i giroconti, che non hanno categoria. Il valore segue sempre l'impostazione
attuale della categoria, anche per i movimenti già registrati. L'importo SHALL essere comunque
restituito per intero.

#### Scenario: Movimento di categoria nascosta
- **WHEN** "Stipendio" ha "Nascondi importo" attivo e l'utente chiede i movimenti di gennaio 2027
- **THEN** l'entrata "Stipendio" di 2.100,00 € ha `importoNascosto` vero e `importo` 2100

#### Scenario: Movimento di categoria non nascosta
- **WHEN** l'utente chiede i movimenti di gennaio 2027 e "Spesa alimentare" non ha "Nascondi importo"
- **THEN** l'uscita di 45,30 € di "Spesa alimentare" ha `importoNascosto` falso

#### Scenario: Giroconto
- **WHEN** l'utente chiede un giroconto da "Conto corrente" a "Contanti"
- **THEN** il giroconto ha `importoNascosto` falso

#### Scenario: Cambio dell'impostazione della categoria
- **WHEN** l'utente attiva "Nascondi importo" su "Regali" e rilegge i movimenti di dicembre 2026
- **THEN** anche le uscite di "Regali" registrate prima del cambio hanno `importoNascosto` vero

#### Scenario: Movimento di un'altra abitazione
- **WHEN** un utente chiede con `GET /api/v1/abitazioni/{abitazioneId}/movimenti/{id}` un movimento
  nascosto di un'abitazione di cui non è membro
- **THEN** il sistema risponde 404 e non restituisce né l'importo né `importoNascosto`

### Requirement: Importi nascosti nell'elenco
Nell'elenco della scheda Movimenti l'app SHALL mostrare `••••` al posto dell'importo dei movimenti
con importo nascosto. Accanto c'è un pulsante a occhio che mostra o rinasconde l'importo solo di
quella riga. Gli importi mostrati SHALL tornare nascosti quando l'utente lascia la scheda. Il
dettaglio del movimento SHALL mostrare sempre l'importo, e i totali del mese restano invariati.

#### Scenario: Elenco con importo nascosto
- **WHEN** l'utente apre i movimenti di gennaio 2027 con l'entrata "Stipendio" nascosta
- **THEN** la riga di "Stipendio" mostra "+ ••••" e il pulsante "Mostra importo"
- **AND** le altre righe mostrano l'importo come prima

#### Scenario: Mostrare l'importo di una riga
- **WHEN** l'utente tocca il pulsante a occhio sulla riga di "Stipendio"
- **THEN** la riga mostra "+2.100,00 €" e il pulsante diventa "Nascondi importo"
- **AND** il dettaglio del movimento non si apre
- **AND** gli altri importi nascosti restano nascosti

#### Scenario: Rinascondere l'importo
- **WHEN** l'utente tocca di nuovo il pulsante a occhio sulla riga di "Stipendio"
- **THEN** la riga torna a mostrare "+ ••••"

#### Scenario: Ritorno alla scheda
- **WHEN** l'utente mostra l'importo di "Stipendio", passa alla scheda Bollette e torna su Movimenti
- **THEN** l'importo di "Stipendio" è di nuovo nascosto

#### Scenario: Dettaglio sempre in chiaro
- **WHEN** l'utente tocca la riga di "Stipendio" senza averne mostrato l'importo
- **THEN** il dettaglio si apre con l'importo 2.100,00 € leggibile e modificabile

#### Scenario: Totali invariati
- **WHEN** gennaio 2027 contiene l'entrata nascosta "Stipendio" di 2.100,00 €
- **THEN** il totale entrate e il saldo del mese la includono e restano sempre visibili

#### Scenario: Movimento in coda offline
- **WHEN** l'utente registra offline un'entrata di categoria "Stipendio", che ha "Nascondi importo"
- **THEN** la riga in coda mostra "+ ••••" con il pulsante a occhio, come i movimenti già salvati

#### Scenario: Categoria non nascosta
- **WHEN** nessuna categoria dell'abitazione ha "Nascondi importo"
- **THEN** l'elenco non mostra alcun pulsante a occhio

### Requirement: Creazione idempotente con chiave del client
La creazione di un movimento SHALL accettare una chiave opzionale generata dal client
(UUID). Se nell'abitazione esiste già un movimento con la stessa chiave, il sistema MUST
rispondere 200 con quel movimento senza crearne un altro, anche per richieste concorrenti.
La chiave MUST NOT essere usata come identificativo del movimento nelle rotte.

#### Scenario: Primo invio
- **WHEN** il client crea un movimento con chiave `6f1c…`
- **THEN** il sistema risponde 201 con il movimento e il suo `Id` numerico

#### Scenario: Invio ripetuto
- **WHEN** il client invia di nuovo la creazione con la stessa chiave `6f1c…`
- **THEN** il sistema risponde 200 con lo stesso movimento e non ne crea un secondo

#### Scenario: Invii concorrenti
- **WHEN** due richieste di creazione con la stessa chiave arrivano nello stesso istante
- **THEN** esiste un solo movimento ed entrambe le risposte lo contengono

#### Scenario: Stessa chiave in un'altra abitazione
- **WHEN** un membro di entrambe le abitazioni crea in "Casa Milano" un movimento con una
  chiave già usata in "Casa al mare"
- **THEN** il sistema crea il movimento in "Casa Milano" e non restituisce quello di "Casa al mare"

#### Scenario: Utente non membro
- **WHEN** un utente invia la creazione con una chiave a un'abitazione di cui non è membro
- **THEN** il sistema risponde 404

### Requirement: Modalità proposte per le entrate
Nel modulo del movimento, con tipo Entrata, l'app SHALL proporre solo le modalità attive su cui
l'entrata sarebbe del membro o condivisa. Se la modalità proposta (predefinita o abituale della
categoria) non è utilizzabile per le entrate, l'app MUST lasciare la modalità vuota.

#### Scenario: Modalità di altri nascoste
- **WHEN** Anna apre il modulo, sceglie il tipo Entrata e apre l'elenco delle modalità
- **THEN** l'elenco contiene "Conto corrente" e "Bonifico Anna" ma non "Bonifico Mario"

#### Scenario: Uscita con tutte le modalità
- **WHEN** Anna registra un'uscita
- **THEN** l'elenco delle modalità contiene anche "Bancomat Mario"

#### Scenario: Modalità abituale non utilizzabile
- **WHEN** Anna sceglie il tipo Entrata e la categoria "Stipendio", che ha "Bonifico Mario" come modalità abituale
- **THEN** la modalità resta vuota e Anna deve sceglierne una

#### Scenario: Passaggio da uscita a entrata
- **WHEN** Anna ha scelto "Bancomat Mario" per un'uscita e poi passa il tipo a Entrata
- **THEN** la modalità si svuota

#### Scenario: Modalità di un'altra abitazione
- **WHEN** si registra in "Casa Milano" un'entrata con l'Id di una modalità di "Casa al mare"
- **THEN** il sistema risponde 400 e non salva nulla

### Requirement: Modulo del movimento con anagrafiche pronte
Il modulo del movimento SHALL aprirsi solo dopo che l'abitazione corrente è nota e le sue anagrafiche sono state lette, dal server o dal dispositivo, anche se l'utente lo richiede prima. Le richieste ripetute durante l'attesa MUST aprire un solo modulo.

#### Scenario: «+» premuto prima del caricamento
- **WHEN** l'utente preme «+» mentre profilo e abitazioni sono ancora in arrivo
- **THEN** il modulo si apre appena le anagrafiche sono lette, con la modalità predefinita selezionata

#### Scenario: Pressioni ripetute
- **WHEN** l'utente preme «+» due volte durante l'attesa
- **THEN** si apre un solo modulo

#### Scenario: Lettura delle anagrafiche fallita
- **WHEN** la lettura delle anagrafiche fallisce
- **THEN** l'app mostra l'errore e il modulo si apre comunque, come oggi

#### Scenario: Isolamento tra abitazioni
- **WHEN** l'utente passa a un'altra abitazione e preme subito «+»
- **THEN** il modulo propone solo categorie, modalità e fornitori della nuova abitazione

### Requirement: Aggiornamento trascinando l'elenco
La pagina Movimenti SHALL aggiornare movimenti, totali e anagrafiche quando l'utente la trascina verso il basso partendo dall'inizio dell'elenco, mostrando un indicatore finché l'aggiornamento non è concluso. L'aggiornamento MUST NOT ricaricare l'app né chiedere di nuovo l'accesso o la biometria, e MUST conservare mese, filtri e testo cercato.

#### Scenario: Aggiornamento riuscito
- **GIVEN** un altro membro ha registrato un movimento nel mese mostrato
- **WHEN** l'utente trascina la pagina verso il basso
- **THEN** il movimento compare in elenco e i totali si aggiornano
- **AND** l'indicatore scompare e non viene richiesto alcun accesso

#### Scenario: Mese e filtri conservati
- **GIVEN** l'utente guarda un mese passato con un filtro attivo
- **WHEN** trascina la pagina verso il basso
- **THEN** restano lo stesso mese e lo stesso filtro

#### Scenario: Trascinamento offline
- **WHEN** l'utente trascina verso il basso senza connessione
- **THEN** l'app mostra i dati salvati sul dispositivo con l'indicazione offline
- **AND** l'indicatore scompare

#### Scenario: Movimenti in coda
- **GIVEN** c'è un movimento in attesa di invio e la connessione è disponibile
- **WHEN** l'utente trascina la pagina verso il basso
- **THEN** l'app tenta subito l'invio
