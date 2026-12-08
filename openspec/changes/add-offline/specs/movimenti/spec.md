# Spec Delta

## ADDED Requirements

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
