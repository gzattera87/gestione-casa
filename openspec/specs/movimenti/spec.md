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
Ogni membro MUST poter modificare o eliminare i movimenti dell'abitazione, anche registrati da altri membri.

#### Scenario: Modifica importo
- **WHEN** l'utente modifica l'importo di un movimento da 45,30 € a 47,30 €
- **THEN** il sistema salva il nuovo importo e aggiorna `ModificatoIl`

#### Scenario: Eliminazione
- **WHEN** l'utente elimina un movimento e conferma
- **THEN** il sistema lo cancella e i totali non lo includono più

### Requirement: Elenco mensile con totali
Il sistema SHALL restituire i movimenti di un mese, ordinati per data decrescente,
con il totale entrate, il totale uscite e il saldo del mese.

#### Scenario: Consultazione mese
- **WHEN** l'utente apre la scheda Movimenti su gennaio 2027
- **THEN** vede i movimenti di gennaio raggruppati per giorno
- **AND** vede totale entrate, totale uscite e differenza

#### Scenario: Filtri
- **WHEN** l'utente filtra per modalità "Satispay" e testo "pizza"
- **THEN** vede solo i movimenti con quella modalità la cui descrizione contiene "pizza"
  (ricerca senza distinzione maiuscole/minuscole)
- **AND** i totali si riferiscono ai soli movimenti filtrati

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
