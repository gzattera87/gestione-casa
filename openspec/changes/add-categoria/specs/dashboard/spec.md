# Spec Delta

## ADDED Requirements

### Requirement: Spese per categoria di utenza
Il sistema SHALL restituire, per l'anno e il precedente, il costo delle bollette per categoria
utenza, per mese e in totale, con le quote di conguaglio (l'intera bolletta se non indicata). La
ripartizione sui mesi è quella del costo utenze (competenza, pagate o no). Le utenze senza
categoria SHALL confluire in "Senza categoria", così che la somma delle categorie coincida con il
totale utenze.

#### Scenario: Due utenze nella stessa categoria
- **WHEN** nel 2027 "Luce casa" costa 700 € e "Gas" 900 €, entrambe in "Spesa energetica", e
  "Fibra" senza categoria costa 360 €
- **THEN** "Spesa energetica" vale 1.600 € e "Senza categoria" 360 €

#### Scenario: Conguagli netti
- **WHEN** in "Spesa energetica" nel 2027 ci sono un conguaglio di 240 € e uno di -20 €,
  entrambi di competenza 2027
- **THEN** la categoria riporta conguagli per 220 €, già compresi nel suo totale

#### Scenario: Quota di conguaglio
- **WHEN** una bolletta di "Gas" di 300 € di competenza 2027 ha quota di conguaglio 120 €
- **THEN** la categoria conta 300 € nel totale e 120 € nei conguagli

#### Scenario: Categoria con dati solo l'anno precedente
- **WHEN** una categoria ha bollette nel 2026 ma non nel 2027
- **THEN** compare nel 2027 con totale 0 e il totale del 2026

#### Scenario: Utente non membro
- **WHEN** un utente chiama la statistica per un'abitazione di cui non è membro
- **THEN** il sistema risponde 404

#### Scenario: Isolamento
- **WHEN** Mario consulta la dashboard di "Casa Milano"
- **THEN** compaiono solo categorie utenze e bollette di "Casa Milano"

### Requirement: Analisi per categoria nella scheda Dashboard
L'app SHALL mostrare la sezione "Utenze per categoria" con, per ogni categoria, il totale
dell'anno, la variazione sull'anno precedente e i conguagli. SHALL offrire un filtro per
categoria che si applica al grafico delle utenze per mese, con il relativo confronto, e al costo
unitario. Il filtro SHALL partire da "Tutte".

#### Scenario: Riepilogo
- **WHEN** l'utente apre la dashboard del 2027
- **THEN** vede "Spesa energetica" con il totale, la variazione sul 2026 e la voce "di cui conguagli"

#### Scenario: Filtro
- **WHEN** l'utente sceglie "Spesa energetica"
- **THEN** il grafico mensile delle utenze e il costo unitario mostrano solo "Luce casa" e "Gas"
- **AND** il confronto con il 2026 riguarda la sola categoria

#### Scenario: Cambio abitazione
- **WHEN** l'utente cambia abitazione con un filtro attivo
- **THEN** il filtro torna a "Tutte"

#### Scenario: Nessuna categoria assegnata
- **WHEN** nessuna bolletta dei due anni appartiene a un'utenza con categoria
- **THEN** la sezione invita ad assegnare una categoria in Impostazioni → Utenze
