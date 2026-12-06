## Why

Serve una base solida su cui costruire tutte le funzionalità: soluzione .NET,
app Ionic, database, autenticazione, deploy gratuito e soprattutto la struttura
multi-abitazione. Tutti i dati economici appartengono a un'**Abitazione**, condivisa
da uno o più utenti, e un utente può far parte di più abitazioni (es. casa
principale e casa al mare). Introdurla dopo significherebbe migrare ogni tabella.

## What Changes

- Creazione della soluzione backend (.NET 10 Minimal API, EF Core, Npgsql) con
  progetti `Casa.Api`, `Casa.Domain`, `Casa.Infrastructure`, `Casa.Tests`.
- Creazione dell'app Ionic + Angular con PWA e shell a schede
  (Movimenti, Bollette, Dashboard, Impostazioni) ancora vuote.
- Login con Google tramite Firebase Authentication; le API accettano solo JWT Firebase validi.
- Entità `Utente`, `Abitazione` e `MembroAbitazione` (relazione molti-a-molti con ruolo).
- Al primo accesso: creazione dell'utente e di una prima abitazione di cui è Amministratore.
- Infrastruttura di "abitazione corrente": rotte `/api/v1/abitazioni/{abitazioneId}/...`,
  verifica di appartenenza, filtro globale per `AbitazioneId`.
- Selettore dell'abitazione corrente nell'app.
- Dockerfile per Cloud Run, deploy PWA su Firebase Hosting, pipeline GitHub Actions.

## Capabilities

### New Capabilities

- `autenticazione`: accesso con Google, provisioning dell'utente, protezione delle API.
- `abitazioni`: abitazioni, appartenenza degli utenti, abitazione corrente, isolamento dei dati.

### Modified Capabilities

Nessuna.

## Impact

- Monorepo: `/backend`, `/frontend`, `/openspec`.
- Servizi esterni: Firebase (Auth + Hosting), GCP (Cloud Run, Artifact Registry), Neon (PostgreSQL).
- Segreti: connection string Neon in Secret Manager / GitHub Secrets.
- Tutte le change successive usano `AbitazioneId` e le rotte annidate sotto l'abitazione.
