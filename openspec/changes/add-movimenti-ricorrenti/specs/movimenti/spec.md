# Spec Delta

## ADDED Requirements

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
