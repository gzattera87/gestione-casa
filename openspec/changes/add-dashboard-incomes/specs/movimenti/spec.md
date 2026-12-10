# Spec Delta

## MODIFIED Requirements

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

## ADDED Requirements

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
