## Why

La struttura multi-abitazione esiste da `setup-fondamenta`, ma ogni utente ha
solo la propria "Casa mia". Servono gli strumenti per creare altre abitazioni,
invitare familiari o coinquilini e gestire chi può fare cosa.

## What Changes

- Creazione, rinomina ed eliminazione di abitazioni.
- Inviti tramite link con codice monouso e scadenza, condivisibile (WhatsApp, email…).
- Accettazione dell'invito da parte di un utente autenticato.
- Elenco membri, cambio ruolo, rimozione membro, uscita volontaria.
- Regola: ogni abitazione ha sempre almeno un Amministratore.

## Capabilities

### New Capabilities

Nessuna.

### Modified Capabilities

- `abitazioni`: aggiunta della gestione delle abitazioni, degli inviti e dei membri.

## Impact

- Tabella `InvitoAbitazione`; migration `AddCondivisioneAbitazione`.
- Endpoint `/api/v1/abitazioni` (CRUD), `/api/v1/abitazioni/{id}/membri`,
  `/api/v1/abitazioni/{id}/inviti`, `/api/v1/inviti/{codice}`.
- Frontend: Impostazioni → Abitazioni, Membri; rotta `/invito/:codice`.
