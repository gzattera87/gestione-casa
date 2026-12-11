# Tasks

## 1. Fonte della versione

- [x] 1.1 Creare il file `VERSION` nella radice con `1.0.0` e portare `frontend/package.json#version` a `1.0.0`; verificare con `cat VERSION` e `npm pkg get version` in `frontend/`

## 2. Backend

- [x] 2.1 Creare `backend/Directory.Build.props` che legge `../VERSION` in `VersionPrefix` (default `0.0.0` se assente), `VersionMetadata` di default `dev`, `InformationalVersion=$(VersionPrefix)+$(VersionMetadata)` e `IncludeSourceRevisionInInformationalVersion=false`; verificare che `dotnet build` produca `Casa.Api.dll` con InformationalVersion `1.0.0+dev`
- [x] 2.2 In `Program.cs` leggere all'avvio l'`AssemblyInformationalVersionAttribute` e aggiungere `versione` alla risposta di `GET /health`; verificare con `dotnet run` e `curl http://localhost:5236/health`
- [x] 2.3 Aggiornare `AutenticazioneTests.Health_risponde_200_senza_autenticazione` perché verifichi che `versione` sia presente e nel formato `X.Y.Z+metadati` (e uguale a `1.0.0+dev` in build locale); verificare con `dotnet test`
- [x] 2.4 Copiare `Directory.Build.props` nel `Dockerfile` prima del `dotnet restore` e aggiungere gli `ARG VERSIONE` e `ARG METADATI_VERSIONE` passati a `dotnet publish` come `-p:VersionPrefix`/`-p:VersionMetadata` (solo se valorizzati); verificare con `docker build --build-arg VERSIONE=1.0.0 --build-arg METADATI_VERSIONE=1.abc1234 ./backend` e `/health` del container

## 3. Frontend

- [x] 3.1 Creare `frontend/scripts/genera-versione.mjs` (legge `../VERSION`, valida `X.Y.Z`, confronta con `package.json`, compone i metadati da `GITHUB_RUN_NUMBER`/`GITHUB_SHA` o `dev`, scrive `src/environments/versione.ts`); aggiungere il file generato a `frontend/.gitignore`; verificare che `node scripts/genera-versione.mjs` crei `export const versione = '1.0.0+dev';` e fallisca con `VERSION` diverso da `package.json`
- [x] 3.2 Collegare lo script agli hook npm `postinstall`, `prestart`, `prebuild`, `prewatch`, `pretest:unit`; verificare che dopo `npm ci` il file esista e che `npm run lint` passi
- [x] 3.3 Creare `core/versione.ts` con la costante `versioneApp` e la funzione pura `stessaVersioneSemantica(a, b)` (ignora i metadati dopo `+`), con `versione.spec.ts` che copre stessa versione, metadati diversi e versioni diverse; verificare con `npm run test:unit`
- [x] 3.4 Estendere `AmbienteService` con il signal `versioneApi` letto da `/health` (null se assente o backend irraggiungibile) e aggiornare `ambiente.service.spec.ts`; verificare con `npm run test:unit`
- [x] 3.5 Aggiungere a `impostazioni.page.html` la sezione "Informazioni" (App, API o "non disponibile", avviso `warning` se disallineate) e i casi in `impostazioni.page.spec.ts` (versioni allineate, solo metadati diversi, disallineate, API null); verificare con `npm run test:unit`
- [x] 3.6 Aggiornare i mock di `/health` negli e2e Playwright (`frontend/e2e/*.spec.ts`) includendo `versione` e aggiungere un test e2e che apre Impostazioni e vede le due versioni; verificare con `npm run test:e2e`

## 4. CI/CD e documentazione

- [ ] 4.1 In `.github/workflows/frontend.yml` aggiungere `VERSION` ai `paths` e sostituire `npx ng build --configuration production` con `npm run build -- --configuration production`; verificare nel log della run che `versione.ts` contenga `<run>.<sha7>`
- [ ] 4.2 In `.github/workflows/backend.yml` aggiungere `VERSION` ai `paths` e passare a `docker build` `--build-arg VERSIONE=$(cat ../VERSION)` e `--build-arg METADATI_VERSIONE=${{ github.run_number }}.${GITHUB_SHA::7}`; verificare dopo il deploy che `/health` di Cloud Run riporti la versione completa
- [x] 4.3 Scrivere `docs/versioning.md` (dove sta la versione, come rilasciarne una nuova modificando `VERSION` e `package.json`, formato dei metadati, significato dell'avviso di disallineamento); verificare che i comandi indicati funzionino come descritti

## 5. Verifica d'insieme

- [ ] 5.1 Dopo il merge su `main` controllare che entrambi i workflow partano, che `/health` in produzione e la pagina Impostazioni della PWA mostrino `1.0.0+<run>.<sha>` e che non compaia l'avviso di disallineamento

## Workflow follow-up

- Archiviare la change dopo la verifica in produzione.
