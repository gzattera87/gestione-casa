# Spec Delta

## ADDED Requirements

### Requirement: Entrate mensili per categoria
Il sistema SHALL restituire, per ogni mese dell'anno, il totale delle entrate sue e condivise
del membro che consulta, con il dettaglio per categoria e il totale dello stesso mese dell'anno
precedente, secondo la data del movimento. Le entrate di altri, le uscite e i giroconti MUST
essere esclusi. Le categorie disattivate SHALL comparire se hanno entrate nell'anno.

#### Scenario: Entrate di gennaio
- **WHEN** a gennaio 2027 Mario ha uno "Stipendio" di 2.100 € su "Conto Mario", sul conto comune c'è un'entrata "Altre entrate" di 150 €
  e Anna ha uno "Stipendio" di 1.800 € su "Conto Anna"
- **THEN** per Mario gennaio vale 2.250 €, con "Stipendio" 2.100 € e "Altre entrate" 150 €
- **AND** per Anna gennaio vale 1.950 €, con "Stipendio" 1.800 € e "Altre entrate" 150 €

#### Scenario: Uscite e giroconti esclusi
- **WHEN** a gennaio 2027 ci sono un'entrata condivisa di 150 €, un'uscita di 300 € e un giroconto di 500 €
- **THEN** le entrate di gennaio valgono 150 €

#### Scenario: Confronto con l'anno precedente
- **WHEN** Mario consulta il 2027 e a gennaio 2026 le sue entrate e quelle condivise erano 2.000 €
- **THEN** gennaio 2027 riporta, per l'anno precedente, 2.000 €
- **AND** il sistema restituisce il totale delle entrate del 2027 e del 2026

#### Scenario: Rimborso di bolletta
- **WHEN** il rimborso di 20 € di una bolletta è incassato il 10/03/2027 con "Bonifico Mario"
- **THEN** le entrate di marzo 2027 includono 20 € in "Rimborsi utenze" sia per Mario sia per Anna

#### Scenario: Anno non valido
- **WHEN** il client chiede le entrate per l'anno 1850
- **THEN** il sistema risponde 400 con un ProblemDetails

#### Scenario: Utente non membro
- **WHEN** un utente che non è membro di "Casa al mare" chiama
  `GET /api/v1/abitazioni/{abitazioneId}/dashboard/entrate` con l'Id di "Casa al mare"
- **THEN** il sistema risponde 404

## MODIFIED Requirements

### Requirement: Scheda Dashboard
L'app SHALL mostrare nella scheda Dashboard, per l'abitazione corrente e l'anno
scelto: il totale delle uscite con la variazione sull'anno precedente, il totale delle entrate
sue e condivise con la variazione sull'anno precedente, la spesa mensile per categoria, le
entrate mensili per categoria, il costo utenze per mese a confronto con l'anno precedente,
il costo unitario per utenza e la spesa per membro.

#### Scenario: Apertura
- **WHEN** l'utente apre la scheda Dashboard
- **THEN** vede i dati dell'anno corrente dell'abitazione corrente

#### Scenario: Cambio anno
- **WHEN** l'utente passa dal 2027 al 2026
- **THEN** tutte le sezioni annuali mostrano il 2026, confrontato con il 2025

#### Scenario: Cambio abitazione
- **WHEN** l'utente passa da "Casa Milano" a "Casa al mare" con il selettore
- **THEN** la dashboard si ricarica con i dati di "Casa al mare"

#### Scenario: Nessun dato
- **WHEN** l'abitazione non ha né movimenti né bollette nell'anno
- **THEN** l'app mostra un messaggio che invita a registrare movimenti e bollette, al posto dei grafici

#### Scenario: Entrate nella dashboard
- **WHEN** Mario apre la dashboard del 2027 con entrate sue e condivise per 27.000 € e 25.000 € nel 2026
- **THEN** vede il riquadro "Entrate 2027" con 27.000 € e +8,0% rispetto al 2026
- **AND** vede il grafico delle entrate mensili per categoria con il confronto con il 2026

#### Scenario: Solo entrate
- **WHEN** nell'anno l'abitazione non ha uscite né bollette ma Mario ha entrate sue
- **THEN** l'app mostra la dashboard con le entrate, non il messaggio di nessun dato

#### Scenario: Nessuna entrata visibile
- **WHEN** nell'anno ci sono uscite ma nessuna entrata sua o condivisa di Anna
- **THEN** Anna vede il riquadro "Entrate" a 0 € e, nella sezione entrate, la nota che non ci sono entrate nell'anno
