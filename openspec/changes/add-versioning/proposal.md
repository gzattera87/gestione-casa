# Proposal

## Why

Oggi l'app non dichiara la propria versione: `frontend/package.json` è fermo a
`0.0.1` e il backend non ne ha una. Dopo un deploy (Firebase Hosting e Cloud Run
vanno in produzione in modo indipendente, e la PWA può restare su una versione
in cache) non c'è modo di capire quale build sta girando sul telefono né se
frontend e API sono allineati. Serve un numero di versione visibile per
segnalare problemi e verificare i rilasci.

## What Changes

- Introdotta una **versione semantica unica** (`MAJOR.MINOR.PATCH`) mantenuta a
  mano in un solo punto del repository, valida sia per il frontend sia per il
  backend.
- La CI (GitHub Actions) arricchisce la versione con i metadati di build:
  numero di run e commit breve (es. `1.0.0+45.abc1234`). Nelle build locali i
  metadati indicano lo sviluppo (es. `1.0.0+dev`).
- Il backend espone la propria versione nella risposta di `GET /health`
  (campo `versione`, accanto a `status` e `ambiente`).
- La pagina **Impostazioni** mostra una sezione "Informazioni" con la versione
  dell'app e quella delle API; se il backend non risponde, la versione API
  appare come non disponibile.
- Se le due versioni semantiche (senza metadati) differiscono, l'app lo
  segnala (es. dopo un deploy parziale o con una PWA in cache).
- La versione di partenza è `1.0.0`.

## Capabilities

### New Capabilities
- `versione-app`: definizione della versione dell'applicazione, sua
  propagazione nelle build di frontend e backend, esposizione via `/health` e
  visualizzazione nell'app (incluso il disallineamento tra app e API).

### Modified Capabilities
<!-- Nessuna: `/health` resta pubblico e risponde 200 come da spec
     `autenticazione`; il nuovo campo è additivo e definito in `versione-app`. -->

## Impact

- **Frontend**: `package.json` (versione), generazione di un file/costante di
  versione al build, `AmbienteService` (o servizio dedicato) per leggere
  `versione` da `/health`, pagina `impostazioni`.
- **Backend**: `Casa.Api.csproj` / `Directory.Build.props` (proprietà
  `Version`/`InformationalVersion`), `Program.cs` (endpoint `/health`),
  `Dockerfile` (argomento di build per i metadati), test `AutenticazioneTests`.
- **CI/CD**: `.github/workflows/frontend.yml` e `backend.yml` passano numero di
  run e SHA al build.
- Nessun impatto su database, API `/api/v1` o dati utente.
