# Setup infrastruttura: resoconto

Riepilogo della configurazione cloud e CI/CD fatta per chiudere la change OpenSpec `setup-fondamenta` (task 1.x e 6.x). Data: 7 dicembre 2026.

## Punti principali

- **Due progetti Google separati.** Firebase (Auth e Hosting) sta in `gestione-casa-69336`. Cloud Run e le risorse collegate stanno in `gestione-casa-api-516923`. Funziona perché il backend valida i token Firebase solo in base all'id del progetto Firebase.
- **Deploy da GitHub senza chiavi verso GCP.** Il workflow del backend si autentica con Workload Identity Federation, accettata solo dal repository `gzattera87/gestione-casa`.
- **Due connection string Neon.** Il backend su Cloud Run usa quella *pooled* (`-pooler`), letta da Secret Manager. Le migrations in pipeline usano quella *diretta*, salvata come segreto GitHub. Entrambe sono in formato Npgsql e puntano al database `casa`.
- **Costi sotto controllo.** Budget alert da 1 €, con avvisi al 50% e al 100%. Cloud Run è configurato con `min-instances=0` e al massimo 2 istanze.
- **URL dell'API noto in anticipo.** Cloud Run assegna al servizio un URL prevedibile, `https://casa-api-665297415089.europe-west1.run.app`, già impostato nel frontend di produzione.

## Riferimenti

| Cosa | Valore |
|---|---|
| Progetto Firebase | `gestione-casa-69336` (numero 74594314757) |
| Progetto GCP (Cloud Run) | `gestione-casa-api-516923` (numero 665297415089) |
| Progetto Neon | `gestione-casa` (`dark-cell-60571417`), regione `aws-eu-central-1`, branch `production` |
| Database | `casa`, owner `neondb_owner` |
| Regione Cloud Run | `europe-west1` |
| Servizio Cloud Run | `casa-api` |
| URL API | `https://casa-api-665297415089.europe-west1.run.app` |
| URL frontend | `https://gestione-casa-69336.web.app` |

## Cosa è stato fatto

### Neon (task 1.3)

- Creato il database `casa` sul branch `production`, accanto al database di default `neondb`.

### Firebase (task 1.1)

- Provider di accesso Google già attivo. Domini autorizzati: `localhost`, `gestione-casa-69336.firebaseapp.com`, `gestione-casa-69336.web.app`.
- Sito Hosting `gestione-casa-69336` già presente. API Firebase Hosting abilitata.
- Creato il service account `github-hosting@gestione-casa-69336.iam.gserviceaccount.com`, con i ruoli Firebase Hosting Admin, API Keys Viewer e Cloud Run Viewer. La sua chiave JSON è solo nel segreto GitHub `FIREBASE_SERVICE_ACCOUNT`: nessuna copia locale.

### Google Cloud (task 1.2)

- Fatturazione attiva. API abilitate: Cloud Run, Artifact Registry, Secret Manager, IAM Credentials, Cloud Build, Billing Budgets.
- Repository Docker `casa` su Artifact Registry, in `europe-west1`.
- Service account di deploy `casa-deploy@gestione-casa-api-516923.iam.gserviceaccount.com`, con i ruoli:
  - Cloud Run Admin
  - Artifact Registry Writer
  - Service Account User
  - Secret Manager Secret Accessor
- Workload Identity: pool `github` con provider OIDC `github`. Ammette solo token con `assertion.repository == 'gzattera87/gestione-casa'`. Il repository può impersonare `casa-deploy`.
- Secret Manager: secret `casa-connection-string` con la connection string pooled. Lo può leggere il service account di runtime di Cloud Run (`665297415089-compute@developer.gserviceaccount.com`).
- Budget "gestione-casa 1 EUR" sull'account di fatturazione, limitato a questo progetto.

### GitHub (task 1.4)

Repository `gzattera87/gestione-casa`, monorepo con `/backend`, `/frontend`, `/openspec`.

Variabili Actions:

| Nome | Valore |
|---|---|
| `GCP_PROJECT_ID` | `gestione-casa-api-516923` |
| `FIREBASE_PROJECT_ID` | `gestione-casa-69336` |

Segreti Actions:

| Nome | Contenuto |
|---|---|
| `GCP_WORKLOAD_IDENTITY_PROVIDER` | `projects/665297415089/locations/global/workloadIdentityPools/github/providers/github` |
| `GCP_SERVICE_ACCOUNT` | `casa-deploy@gestione-casa-api-516923.iam.gserviceaccount.com` |
| `NEON_MIGRATIONS_CONNECTION_STRING` | connection string Neon diretta (senza `-pooler`), database `casa` |
| `FIREBASE_SERVICE_ACCOUNT` | chiave JSON di `github-hosting` |

### Modifiche al codice

- `.github/workflows/backend.yml`: aggiunte le origini CORS di produzione (`https://<firebase>.web.app` e `https://<firebase>.firebaseapp.com`) come variabili d'ambiente di Cloud Run. Prima l'elenco era vuoto e il frontend online avrebbe ricevuto errori CORS.
- `frontend/src/environments/environment.prod.ts`: `apiUrl` punta al servizio Cloud Run.
- `frontend/.firebaserc`: progetto di default `gestione-casa-69336`.

### CI/CD (task 6.x)

Un push su `main` avvia due workflow:

- **Backend:** build e test, push dell'immagine su Artifact Registry, migration bundle EF Core applicato a Neon, poi deploy su Cloud Run.
- **Frontend:** lint, test unitari e build di produzione, poi deploy su Firebase Hosting (canale `live`).

### Correzioni emerse al primo deploy

I primi run della pipeline hanno fatto emergere tre problemi, tutti nel codice e non nella configurazione cloud:

| Problema | Causa | Correzione |
|---|---|---|
| `npm ci` fallisce sul runner (`Missing: @emnapi/core@2.0.0-beta.2 from lock file`) | Bug di npm: il lock generato su Windows omette le dipendenze di `@rolldown/binding-wasm32-wasi` | `@emnapi/core` e `@emnapi/runtime` `2.0.0-beta.2` aggiunte come devDependencies esplicite |
| Build Docker: `NETSDK1094` (ReadyToRun) | Il `dotnet restore` nel Dockerfile non scaricava il pacchetto crossgen | `-p:PublishReadyToRun=true` aggiunto anche al restore |
| Migration bundle: `project.assets.json not found` | Nel job di deploy mancava il restore dei progetti | `dotnet restore` prima di `dotnet ef migrations bundle` |
| Lint frontend: Prettier su `environment*.ts` | Config Firebase incollata non formattata | File formattati con Prettier |

Nota: i trigger `push` di GitHub Actions sono arrivati con qualche minuto di ritardo. Se un push non sembra avviare nulla, conviene aspettare prima di lanciare i workflow a mano, per evitare esecuzioni doppie.

### Verifica finale

Workflow Backend e Frontend completati con successo sul commit `3e441e9`. Controlli sull'ambiente di produzione:

| Controllo | Esito |
|---|---|
| `GET /health` | 200 `{"status":"ok"}` |
| `GET /api/v1/me` senza token | 401 |
| Preflight CORS da `https://gestione-casa-69336.web.app` | 204, origine ammessa |
| Frontend `https://gestione-casa-69336.web.app` | 200, app caricata |

Tutti i 31 task di `setup-fondamenta` risultano completati.

## Prossimi passi

- Primo accesso reale con Google dal frontend di produzione. Deve creare l'utente, l'abitazione "Casa mia" e il ruolo di amministratore.
- Archiviare la change `setup-fondamenta` (`openspec archive`).
- Iniziare `add-anagrafiche`.

## Ambiente dev e produzione

Il backend pubblicato usa il branch Neon `production`, database `casa`. Nella fase iniziale usava il branch `dev` (`br-blue-water-bgcx5pct`), che resta disponibile e non ha scadenza.

- **Scelta dell'ambiente:** la variabile `AMBIENTE` in `.github/workflows/backend.yml`, con valore `dev` oppure `produzione`.
  - In `dev` le migrations usano il segreto GitHub `NEON_MIGRATIONS_CONNECTION_STRING_DEV`.
  - In `dev` Cloud Run legge il secret `casa-connection-string-dev`.
  - In `produzione` si usano i segreti senza suffisso, che restano invariati.
- **Indicatore in interfaccia:** il backend riceve `App__Ambiente` e lo espone in `GET /health`. Il frontend mostra un'etichetta in alto al centro quando l'ambiente non è `produzione`: `DEV` sul backend pubblicato, `LOCALE` in sviluppo locale.
- **Cambio di ambiente:** imposta `AMBIENTE` e fai push su `main`. Le migrations vengono applicate al branch scelto prima del deploy. I dati non vengono copiati da un branch all'altro.

## Manutenzione

- **Cambiare la password Neon:** aggiorna il secret `casa-connection-string` con `gcloud secrets versions add` e il segreto GitHub `NEON_MIGRATIONS_CONNECTION_STRING`.
- **Ruotare la chiave Firebase:** crea una nuova chiave per `github-hosting`, aggiorna `FIREBASE_SERVICE_ACCOUNT`, poi elimina la chiave vecchia.
- **Aggiungere un dominio personalizzato:** aggiungilo ai domini autorizzati di Firebase Auth e alle variabili `Cors__Origini__N` in `backend.yml`.
