# Installare Gestione Casa su un nuovo ambiente

Guida per chi vuole un'installazione propria dell'applicazione, con database, progetti Firebase e Google Cloud e repository GitHub propri.

> **Prima di iniziare.** L'app gestisce già più utenti. Al primo accesso con Google, ogni persona riceve un'abitazione "Casa mia" separata e ne diventa amministratore. Se servono solo dati propri, basta usare l'istanza già pubblicata. Questa guida serve quando si vuole un'infrastruttura del tutto indipendente.

## 0. Cosa serve

- **Account:** GitHub, Google (per Firebase e Google Cloud, con fatturazione attiva per Cloud Run) e Neon.
- **Programmi:** git, .NET 10 SDK, Node 24, Docker, `gcloud` CLI ed eventualmente `firebase` CLI.

## 1. Ottenere il codice

> ⚠️ **Non passare mai la cartella di lavoro zippata.** `.env.local` contiene la connection string Neon del proprietario, password compresa. Anche `.neon` e `.vscode/chrome-debug` sono personali. Questi file sono esclusi da `.gitignore`, quindi il codice va passato **solo tramite git**.

- **Repository pubblico:** fork, oppure clone.
- **Repository privato:** il proprietario aggiunge il nuovo utente come collaboratore, poi:
  ```bash
  git clone https://github.com/gzattera87/gestione-casa.git
  cd gestione-casa
  git remote set-url origin https://github.com/UTENTE/gestione-casa.git   # repo vuoto e privato del nuovo utente
  git push -u origin main
  ```

La Workload Identity di ogni installazione accetta solo il proprio repository: un fork non può fare deploy sul Google Cloud di un altro.

## 2. Neon (database)

1. Crea un progetto Neon (regione consigliata `aws-eu-central-1`). Sul branch `production` crea il database **`casa`**.
2. Dal pannello "Connect" copia due connection string, entrambe in **formato Npgsql** (`Host=...;Database=casa;Username=...;Password=...;SSL Mode=Require`):
   - **pooled** (host con `-pooler`): per Cloud Run;
   - **diretta** (senza `-pooler`): per le migrations.

## 3. Firebase (login e hosting)

1. Crea un progetto Firebase.
2. **Authentication → Metodo di accesso:** attiva **Google**. I domini `localhost`, `<id>.web.app` e `<id>.firebaseapp.com` risultano già autorizzati.
3. **Impostazioni progetto → Le tue app:** aggiungi un'app **Web** e copia la configurazione (apiKey, authDomain, projectId, storageBucket, messagingSenderId, appId).
4. Attiva **Hosting**.
5. **Service account per il deploy:** in Google Cloud Console, nel progetto Firebase, crea il service account `github-hosting`. Assegnagli i ruoli *Firebase Hosting Admin*, *API Keys Viewer* e *Cloud Run Viewer*, poi genera una chiave JSON. Serve al punto 6; dopo, cancella il file dal PC.

## 4. Google Cloud (backend su Cloud Run)

Si consiglia un progetto GCP separato da Firebase, così la fatturazione resta solo dove serve. Crea il progetto, collega la fatturazione e annota **ID** e **numero** del progetto. Poi esegui questi comandi, sostituendo `PROGETTO`, `NUMERO` e `UTENTE`:

```bash
gcloud config set project PROGETTO

gcloud services enable run.googleapis.com artifactregistry.googleapis.com \
  secretmanager.googleapis.com iamcredentials.googleapis.com \
  cloudbuild.googleapis.com billingbudgets.googleapis.com

# Repository Docker
gcloud artifacts repositories create casa --repository-format=docker --location=europe-west1

# Service account di deploy
gcloud iam service-accounts create casa-deploy
SA=casa-deploy@PROGETTO.iam.gserviceaccount.com
for r in roles/run.admin roles/artifactregistry.writer roles/iam.serviceAccountUser roles/secretmanager.secretAccessor; do
  gcloud projects add-iam-policy-binding PROGETTO --member=serviceAccount:$SA --role=$r
done

# Workload Identity: solo il proprio repository può fare deploy
gcloud iam workload-identity-pools create github --location=global
gcloud iam workload-identity-pools providers create-oidc github \
  --location=global --workload-identity-pool=github \
  --issuer-uri=https://token.actions.githubusercontent.com \
  --attribute-mapping="google.subject=assertion.sub,attribute.repository=assertion.repository" \
  --attribute-condition="assertion.repository == 'UTENTE/gestione-casa'"
gcloud iam service-accounts add-iam-policy-binding $SA --role=roles/iam.workloadIdentityUser \
  --member="principalSet://iam.googleapis.com/projects/NUMERO/locations/global/workloadIdentityPools/github/attribute.repository/UTENTE/gestione-casa"

# Connection string POOLED in Secret Manager, leggibile da Cloud Run
echo -n "Host=...-pooler...;Database=casa;..." | gcloud secrets create casa-connection-string --data-file=-
gcloud secrets add-iam-policy-binding casa-connection-string \
  --member=serviceAccount:NUMERO-compute@developer.gserviceaccount.com \
  --role=roles/secretmanager.secretAccessor
```

Facoltativo ma consigliato: in **Fatturazione → Budget** crea un budget da 1 € con avvisi al 50% e al 100%.

L'URL dell'API si conosce già prima del deploy: `https://casa-api-NUMERO.europe-west1.run.app`.

## 5. File da modificare

I riferimenti all'installazione originale compaiono nel codice solo in questi file:

| File | Cosa cambiare |
|---|---|
| `frontend/src/environments/environment.prod.ts` | `apiUrl` con il proprio URL Cloud Run; blocco `firebase` con la propria configurazione web |
| `frontend/src/environments/environment.ts` | blocco `firebase` (`apiUrl` resta su localhost) |
| `frontend/.firebaserc` | `"default": "<id-firebase>"` |
| `backend/src/Casa.Api/appsettings.Development.json` | `Firebase.ProjectId` con il proprio id Firebase |
| `docs/setup-infrastruttura.md` | descrive l'installazione originale: da aggiornare o cancellare |
| `frontend/capacitor.config.ts` (facoltativo) | `appId`, solo per l'app mobile |

Dopo le modifiche lancia `npx prettier --write src/environments` dalla cartella `frontend`. Altrimenti il lint della pipeline fallisce.

## 6. GitHub: variabili e segreti

In **Settings → Secrets and variables → Actions** del proprio repository:

**Variables**

| Nome | Valore |
|---|---|
| `GCP_PROJECT_ID` | id del progetto Cloud Run |
| `FIREBASE_PROJECT_ID` | id del progetto Firebase |

**Secrets**

| Nome | Valore |
|---|---|
| `GCP_WORKLOAD_IDENTITY_PROVIDER` | `projects/NUMERO/locations/global/workloadIdentityPools/github/providers/github` |
| `GCP_SERVICE_ACCOUNT` | `casa-deploy@PROGETTO.iam.gserviceaccount.com` |
| `NEON_MIGRATIONS_CONNECTION_STRING` | connection string Neon **diretta** |
| `FIREBASE_SERVICE_ACCOUNT` | contenuto del JSON del punto 3.5 |

Lascia `AMBIENTE: produzione` in `.github/workflows/backend.yml`. Così i segreti `_DEV` non servono.

## 7. Primo deploy e verifica

1. Fai push su `main`. I workflow partono solo quando cambiano file in `backend/**` o `frontend/**`. Se uno non parte, avvialo a mano da **Actions → Backend / Frontend → Run workflow**. Il backend applica le migrations a Neon, poi pubblica su Cloud Run.
2. Controlli:
   - `https://casa-api-NUMERO.europe-west1.run.app/health` deve rispondere `{"status":"ok"}`;
   - `https://<id-firebase>.web.app` deve aprire l'app;
   - al primo accesso con Google vengono creati l'utente, l'abitazione "Casa mia" e il ruolo di amministratore.

## 8. Sviluppo in locale (facoltativo)

```bash
docker compose up -d --wait                       # PostgreSQL locale
cd backend
dotnet tool restore
dotnet ef database update --project src/Casa.Infrastructure --startup-project src/Casa.Api
dotnet run --project src/Casa.Api                 # http://localhost:5236
cd ../frontend && npm ci && npm start
```

Le migrations vanno lanciate a mano: il backend non le applica da solo all'avvio. In locale l'interfaccia mostra l'etichetta "LOCALE".
