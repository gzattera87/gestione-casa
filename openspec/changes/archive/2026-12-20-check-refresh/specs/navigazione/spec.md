# Spec Delta

## ADDED Requirements

### Requirement: Nessuna ricarica trascinando
Trascinare una pagina verso il basso MUST NOT ricaricare l'app, qualunque sia la pagina aperta. Il trascinamento aggiorna solo i dati delle pagine che offrono un aggiornamento proprio.

#### Scenario: Pagina senza aggiornamento proprio
- **WHEN** l'utente, dall'inizio della pagina Bollette, trascina verso il basso
- **THEN** l'app non si ricarica e la pagina resta com'è

#### Scenario: Pagina con aggiornamento proprio
- **WHEN** l'utente trascina verso il basso la pagina Movimenti
- **THEN** si aggiornano i dati e l'app non si ricarica
