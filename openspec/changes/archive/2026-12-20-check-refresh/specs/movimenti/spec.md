# Spec Delta

## ADDED Requirements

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
