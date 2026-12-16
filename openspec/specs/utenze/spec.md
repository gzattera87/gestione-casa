# utenze Specification

## Purpose

Censire le utenze dell'abitazione (luce, gas, acqua, internet, ecc.) con fornitore, codice di fornitura, unità di misura del consumo e modalità di pagamento abituale, come base a cui collegare le bollette.

## Requirements

### Requirement: Gestione utenze
Ogni membro MUST poter creare, modificare e consultare le utenze dell'abitazione. Ogni utenza
ha nome, tipo (Luce, Gas, Acqua, Internet, Telefono, Rifiuti, Condominio, Altro),
fornitore opzionale scelto dall'anagrafica fornitori, codice di fornitura opzionale (POD, PDR,
matricola), unità di misura del consumo, modalità di pagamento abituale opzionale e pagamento
automatico.

#### Scenario: Creazione utenza luce
- **WHEN** l'utente crea "Luce casa" di tipo Luce, fornitore "EnergiaX" scelto dall'anagrafica,
  POD "IT001E12345678"
- **THEN** il sistema la salva con un `Id` numerico generato, `fornitoreId` e `fornitoreNome`
  "EnergiaX"
- **AND** l'unità di misura proposta è kWh

#### Scenario: Unità di misura predefinita per tipo
- **WHEN** l'utente sceglie il tipo Gas, Acqua oppure Internet
- **THEN** l'unità proposta è rispettivamente Smc, m³, nessuna

#### Scenario: Nome duplicato
- **WHEN** l'utente crea un'utenza con lo stesso nome di un'utenza esistente dell'abitazione
- **THEN** il sistema risponde 409

#### Scenario: Fornitore disattivato
- **WHEN** l'utente crea un'utenza con un fornitore disattivato
- **THEN** il sistema risponde 400 indicando il campo `fornitoreId`

#### Scenario: Fornitore di un'altra abitazione
- **WHEN** si crea in "Casa Milano" un'utenza con l'Id di un fornitore di "Casa al mare"
- **THEN** il sistema risponde 400 e non salva nulla

### Requirement: Disattivazione utenza
Il sistema MUST disattivare, e non cancellare, un'utenza con bollette registrate o collegata a
movimenti ricorrenti.

#### Scenario: Cambio fornitore
- **WHEN** l'utente disattiva "Luce casa" e crea "Luce casa – nuovo fornitore"
- **THEN** le bollette della vecchia utenza restano consultabili
- **AND** la vecchia utenza non è proposta per le nuove bollette

#### Scenario: Utenza collegata a una ricorrenza
- **WHEN** l'utente elimina "Fibra casa", che non ha bollette ma è collegata alla ricorrenza
  "Internet"
- **THEN** il sistema disattiva l'utenza invece di cancellarla

### Requirement: Isolamento utenze tra abitazioni
Il sistema MUST rendere le utenze visibili e modificabili solo dai membri dell'abitazione.

#### Scenario: Utenza di un'altra abitazione
- **WHEN** un utente chiama `GET /api/v1/abitazioni/{abitazioneId}/utenze/{id}` con l'Id
  di un'utenza di un'altra abitazione
- **THEN** il sistema risponde 404

### Requirement: Fornitore dell'utenza
Il fornitore di un'utenza MUST essere scelto tra i fornitori attivi dell'abitazione; un
fornitore disattivato già indicato resta accettato in modifica. L'utenza SHALL restituire Id e
nome del fornitore.

#### Scenario: Fornitore disattivato già indicato
- **WHEN** l'utente modifica il codice di fornitura di "Luce casa", il cui fornitore "EnergiaX"
  è stato disattivato, senza cambiare fornitore
- **THEN** il sistema salva la modifica e mantiene "EnergiaX"

#### Scenario: Fornitore disattivato nuovo
- **WHEN** l'utente imposta su un'utenza un fornitore disattivato non già indicato
- **THEN** il sistema risponde 400 indicando il campo `fornitoreId`

### Requirement: Pagamento automatico dell'utenza
Ogni membro MUST poter indicare se un'utenza è pagata con addebito automatico (RID/SDD). Il
flag vale `false` se non indicato e SHALL determinare se le bollette generate da una
ricorrenza collegata all'utenza siano registrate già pagate.

#### Scenario: Attivazione
- **WHEN** l'utente attiva "Pagamento automatico" su "Fibra casa"
- **THEN** il sistema lo salva e l'utenza riporta `pagamentoAutomatico = true`
- **AND** l'elenco delle utenze mostra "Addebito automatico" accanto a "Fibra casa"

#### Scenario: Utenza esistente
- **WHEN** l'utente consulta un'utenza creata prima di questa funzione
- **THEN** l'utenza ha `pagamentoAutomatico = false`

### Requirement: Fornitori esistenti nell'anagrafica
All'introduzione dell'anagrafica fornitori, il sistema SHALL creare per ogni abitazione un
fornitore per ogni testo di fornitore delle sue utenze (senza spazi iniziali e finali, senza
distinzione maiuscole/minuscole) e collegarvi le utenze. Nessun fornitore MUST andare perso.

#### Scenario: Migrazione
- **WHEN** in "Casa Milano" le utenze "Luce casa" e "Gas casa" hanno fornitore "EnergiaX" e
  "energiax " e "Fibra casa" non ha fornitore
- **THEN** dopo l'aggiornamento "Casa Milano" ha un solo fornitore "EnergiaX", collegato a
  "Luce casa" e "Gas casa", e "Fibra casa" resta senza fornitore

#### Scenario: Stesso fornitore in due abitazioni
- **WHEN** "EnergiaX" è indicato in utenze di "Casa Milano" e di "Casa al mare"
- **THEN** ogni abitazione ha il proprio fornitore "EnergiaX"

### Requirement: Categoria dell'utenza
Ogni membro MUST poter assegnare a un'utenza una categoria utenza facoltativa, scelta tra quelle
attive dell'abitazione; una categoria disattivata già assegnata resta accettata in modifica.
L'utenza SHALL restituire Id e nome della categoria, mostrata nell'elenco delle utenze.

#### Scenario: Assegnazione
- **WHEN** l'utente assegna "Spesa energetica" a "Luce casa"
- **THEN** l'utenza riporta `categoriaUtenzaId` e `categoriaUtenzaNome` e l'elenco delle utenze
  mostra "Spesa energetica"

#### Scenario: Nessuna categoria
- **WHEN** l'utente crea "Fibra" senza indicare la categoria
- **THEN** il sistema la salva con `categoriaUtenzaId` nullo

#### Scenario: Categoria disattivata nuova
- **WHEN** l'utente assegna a un'utenza una categoria disattivata non già assegnata
- **THEN** il sistema risponde 400 indicando il campo `categoriaUtenzaId`

#### Scenario: Categoria di un'altra abitazione
- **WHEN** si crea in "Casa Milano" un'utenza con una categoria di "Casa al mare"
- **THEN** il sistema risponde 400 e non salva nulla
