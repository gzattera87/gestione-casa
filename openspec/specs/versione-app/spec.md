# versione-app Specification

## Purpose

Permette di sapere quale versione dell'app e delle API è in esecuzione, per
verificare i rilasci, segnalare problemi e riconoscere frontend e backend
disallineati.

## Requirements

### Requirement: Versione semantica unica
Il sistema MUST avere un'unica versione semantica `MAJOR.MINOR.PATCH`, definita
in un solo punto del repository e condivisa da frontend e backend. La versione
iniziale MUST essere `1.0.0`.

#### Scenario: Stessa versione nelle due build
- **GIVEN** la versione del repository è `1.2.0`
- **WHEN** frontend e backend vengono compilati dallo stesso commit
- **THEN** entrambi riportano la versione semantica `1.2.0`

### Requirement: Metadati di build
La versione completa MUST essere la versione semantica seguita da `+` e dai
metadati di build. Nelle build della CI i metadati MUST contenere il numero di
esecuzione della pipeline e lo SHA breve (7 caratteri) del commit; nelle build
locali MUST essere `dev`.

#### Scenario: Build in CI
- **GIVEN** la versione semantica `1.2.0`, la run numero 45 e il commit `abc1234def`
- **WHEN** la CI compila l'app
- **THEN** la versione completa è `1.2.0+45.abc1234`

#### Scenario: Build locale
- **GIVEN** la versione semantica `1.2.0`
- **WHEN** l'app viene compilata o avviata in locale senza metadati della CI
- **THEN** la versione completa è `1.2.0+dev`

### Requirement: Versione delle API in /health
Il backend MUST includere la propria versione completa nel campo `versione`
della risposta di `GET /health`, che resta pubblico, oltre a `status` e
`ambiente`.

#### Scenario: Lettura della versione API
- **WHEN** un client non autenticato chiama `GET /health`
- **THEN** il sistema risponde 200 con un JSON che contiene `status`, `ambiente` e `versione`

#### Scenario: Nessun dato di abitazione esposto
- **WHEN** un client chiama `GET /health`
- **THEN** la risposta non contiene dati di alcuna abitazione né dell'utente, ma solo informazioni tecniche sul servizio

### Requirement: Visualizzazione delle versioni
La pagina Impostazioni MUST mostrare una sezione "Informazioni" con la versione
completa dell'app e quella delle API. Se le API non rispondono, la versione API
MUST risultare "non disponibile" senza bloccare la pagina.

#### Scenario: Versioni disponibili
- **GIVEN** l'app è alla versione `1.2.0+45.abc1234` e `/health` risponde con versione `1.2.0+44.def5678`
- **WHEN** l'utente apre Impostazioni
- **THEN** vede "App 1.2.0+45.abc1234" e "API 1.2.0+44.def5678"

#### Scenario: API non raggiungibili
- **GIVEN** il backend non risponde (es. dispositivo offline)
- **WHEN** l'utente apre Impostazioni
- **THEN** vede la versione dell'app e, per le API, "non disponibile"

### Requirement: Segnalazione del disallineamento
Quando la versione semantica dell'app differisce da quella delle API (ignorando
i metadati di build), la sezione "Informazioni" MUST segnalarlo in modo
visibile. Metadati diversi con la stessa versione semantica MUST NOT generare
segnalazioni.

#### Scenario: Versioni disallineate
- **GIVEN** l'app è alla versione `1.1.0+40.aaa1111` e le API alla `1.2.0+45.abc1234`
- **WHEN** l'utente apre Impostazioni
- **THEN** l'app mostra un avviso che app e API hanno versioni diverse

#### Scenario: Solo metadati diversi
- **GIVEN** l'app è alla versione `1.2.0+45.abc1234` e le API alla `1.2.0+44.def5678`
- **WHEN** l'utente apre Impostazioni
- **THEN** non viene mostrato alcun avviso di disallineamento
