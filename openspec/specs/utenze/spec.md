# utenze Specification

## Purpose

Censire le utenze dell'abitazione (luce, gas, acqua, internet, ecc.) con fornitore, codice di fornitura, unità di misura del consumo e modalità di pagamento abituale, come base a cui collegare le bollette.

## Requirements

### Requirement: Gestione utenze
Ogni membro MUST poter creare, modificare e consultare le utenze dell'abitazione. Ogni utenza
ha nome, tipo (Luce, Gas, Acqua, Internet, Telefono, Rifiuti, Condominio, Altro),
fornitore opzionale, codice di fornitura opzionale (POD, PDR, matricola),
unità di misura del consumo e modalità di pagamento abituale opzionale.

#### Scenario: Creazione utenza luce
- **WHEN** l'utente crea "Luce casa" di tipo Luce, fornitore "EnergiaX", POD "IT001E12345678"
- **THEN** il sistema la salva con un `Id` numerico generato
- **AND** l'unità di misura proposta è kWh

#### Scenario: Unità di misura predefinita per tipo
- **WHEN** l'utente sceglie il tipo Gas, Acqua oppure Internet
- **THEN** l'unità proposta è rispettivamente Smc, m³, nessuna

#### Scenario: Nome duplicato
- **WHEN** l'utente crea un'utenza con lo stesso nome di un'utenza esistente dell'abitazione
- **THEN** il sistema risponde 409

### Requirement: Disattivazione utenza
Il sistema MUST disattivare, e non cancellare, un'utenza con bollette registrate.

#### Scenario: Cambio fornitore
- **WHEN** l'utente disattiva "Luce casa" e crea "Luce casa – nuovo fornitore"
- **THEN** le bollette della vecchia utenza restano consultabili
- **AND** la vecchia utenza non è proposta per le nuove bollette

### Requirement: Isolamento utenze tra abitazioni
Il sistema MUST rendere le utenze visibili e modificabili solo dai membri dell'abitazione.

#### Scenario: Utenza di un'altra abitazione
- **WHEN** un utente chiama `GET /api/v1/abitazioni/{abitazioneId}/utenze/{id}` con l'Id
  di un'utenza di un'altra abitazione
- **THEN** il sistema risponde 404
