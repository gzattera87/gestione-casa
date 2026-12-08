# Spec Delta

## ADDED Requirements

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

## MODIFIED Requirements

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
