# Design

## Context

Vedi proposal.md per la motivazione e `specs/versione-app/spec.md` per i
requisiti. Stato attuale rilevante:

- `frontend/package.json` ha `"version": "0.0.1"`, non usato da nessuna parte.
- Il backend non definisce `Version` nei `.csproj` e non esiste
  `Directory.Build.props`.
- `GET /health` (`backend/src/Casa.Api/Program.cs`) risponde
  `{ status, ambiente }`, è anonimo ed è già letto all'avvio dal frontend in
  `core/ambiente.service.ts` per l'etichetta DEV.
- Il `Dockerfile` del backend ha come contesto di build la cartella `backend/`:
  non vede file del frontend né della radice del repository.
- La CI (`frontend.yml`) esegue `npx ng build --configuration production`;
  `backend.yml` esegue `dotnet build/test` e poi `docker build`.

## Goals / Non-Goals

**Goals:**
- Una sola fonte per la versione semantica, letta da entrambe le build.
- Metadati di build automatici in CI, `dev` in locale, senza file modificati
  nel working tree a ogni build.
- Riutilizzare la chiamata a `/health` già esistente, senza nuove richieste.

**Non-Goals:**
- Incremento automatico della versione, changelog, tag o release GitHub.
- Versioning delle API REST (resta `/api/v1`).
- Versioni native Android/iOS (`versionCode`/`versionName`): Capacitor non ha
  ancora progetti nativi nel repo; si aggiungeranno usando la stessa fonte.
- Forzare l'aggiornamento della PWA quando le versioni sono disallineate
  (solo segnalazione).

## Decisions

### D1 — File `VERSION` nella radice del repository
Contiene solo `1.0.0` (una riga). Per rilasciare si modifica questo file.

- *Alternativa: `frontend/package.json`*. Scartata: il backend (MSBuild e
  Docker con contesto `backend/`) dovrebbe fare il parsing di un JSON del
  frontend.
- *Alternativa: `Directory.Build.props` del backend*. Scartata: il frontend
  dovrebbe leggere XML MSBuild.
- *Alternativa: tag git*. Scartata dall'utente in fase di proposta.

`frontend/package.json` viene portato a `1.0.0` per coerenza ma non è la fonte;
un controllo nello script del frontend (D3) fallisce se i due divergono, così
non si dimentica.

### D2 — Formato della versione completa
`<semver>+<run>.<sha7>` in CI, `<semver>+dev` in locale (SemVer 2.0 build
metadata). Il confronto per il disallineamento usa solo la parte prima di `+`.

### D3 — Frontend: file generato al build
Script `frontend/scripts/genera-versione.mjs` (Node, senza dipendenze):
1. legge `../VERSION` e valida il formato `X.Y.Z`;
2. verifica che coincida con `package.json#version`;
3. compone i metadati da `GITHUB_RUN_NUMBER` e `GITHUB_SHA` (se presenti)
   altrimenti `dev`;
4. scrive `src/environments/versione.ts`:
   `export const versione = '1.0.0+45.abc1234';`

Il file generato è in `.gitignore`. Lo script è collegato agli hook npm
`prestart`, `prebuild`, `prewatch`, `pretest:unit` e `postinstall` (così
esiste sempre dopo `npm ci`, anche per lint e typecheck). In CI il passo di
build diventa `npm run build -- --configuration production` così passa da
`prebuild` con le variabili di GitHub.

- *Alternativa: `define` in `angular.json`*. Scartata: è statico, non legge
  variabili d'ambiente.
- *Alternativa: file committato*. Scartata: ogni build sporcherebbe il
  working tree.

### D4 — Backend: `Directory.Build.props` + argomenti MSBuild
Nuovo `backend/Directory.Build.props`:
- se esiste `$(MSBuildThisFileDirectory)../VERSION` lo legge
  (`ReadLinesFromFile` in un target iniziale oppure
  `$([System.IO.File]::ReadAllText(...).Trim())`) e imposta `VersionPrefix`;
- `VersionMetadata` di default `dev`, sovrascrivibile da riga di comando;
- `InformationalVersion = $(VersionPrefix)+$(VersionMetadata)`;
- `IncludeSourceRevisionInInformationalVersion=false`, altrimenti l'SDK .NET
  aggiunge da sé `+<sha completo>` e rompe il formato.

Nel `Dockerfile` (contesto `backend/`, il file `VERSION` non è visibile) due
`ARG`: `VERSIONE` e `METADATI_VERSIONE`, passati a `dotnet publish` come
`-p:VersionPrefix=$VERSIONE -p:VersionMetadata=$METADATI_VERSIONE`. In
`backend.yml` il passo di build legge `VERSION` e passa
`--build-arg VERSIONE=$(cat ../VERSION) --build-arg METADATI_VERSIONE=${{ github.run_number }}.${GITHUB_SHA::7}`.
Se gli `ARG` sono vuoti (build Docker locale) vale il default `0.0.0+dev`
del props, segnale evidente di immagine non costruita dalla CI.

- *Alternativa: variabile d'ambiente su Cloud Run*. Scartata: la versione
  deve appartenere all'immagine, non alla configurazione del deploy.

### D5 — Endpoint `/health`
La versione è letta una volta all'avvio da
`Assembly.GetEntryAssembly()!.GetCustomAttribute<AssemblyInformationalVersionAttribute>()`.

| Metodo | Path | Auth | Request | Response 200 |
|---|---|---|---|---|
| GET | `/health` | anonimo | — | `{ "status": "ok", "ambiente": "produzione", "versione": "1.0.0+45.abc1234" }` |

Campo aggiunto, compatibile con i client esistenti. Nessuna tabella, colonna o
migrazione coinvolta.

### D6 — Frontend: lettura e visualizzazione
- `AmbienteService` (già chiama `/health` all'avvio) aggiunge il signal
  `versioneApi: string | null` letto dalla stessa risposta. Nessuna nuova
  richiesta HTTP.
- Nuova funzione pura `stessaVersioneSemantica(a, b)` in `core/versione.ts`,
  insieme alla costante `versioneApp` re-esportata dal file generato.
- In `impostazioni.page.html` una nuova `ion-list` "Informazioni" prima di
  "Esci", con due `ion-item` ("App", "API") e, se disallineate, una nota in
  colore `warning`. Se `versioneApi` è `null` si mostra "non disponibile".

## Risks / Trade-offs

- [Si aggiorna `VERSION` ma non `package.json`] → lo script del frontend
  fallisce in CI e in locale con un messaggio chiaro.
- [Deploy di solo frontend o solo backend: i workflow sono filtrati per path,
  quindi una modifica solo a `VERSION` non fa partire nessuno dei due] →
  aggiungere `VERSION` ai `paths` di entrambi i workflow.
- [PWA in cache con versione vecchia] → è proprio il caso che l'avviso di
  disallineamento rende visibile; l'aggiornamento resta gestito dal service
  worker.
- [`dotnet test` in CI compila con metadati `dev`] → accettabile: conta solo la
  versione dell'immagine pubblicata.

## Migration Plan

1. Merge su `main`: i due workflow partono (entrambi includono `VERSION` nei
   path) e pubblicano frontend e backend con `1.0.0+<run>.<sha>`.
2. Verifica: `GET /health` mostra `versione`; in Impostazioni compaiono le due
   versioni senza avviso.
3. Rollback: revert del commit; il campo in `/health` è additivo, nessun dato
   coinvolto.
