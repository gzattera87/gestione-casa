# Promemoria delle scadenze (notifiche push)

Ogni giorno alle 9:00 (ora italiana) i membri di un'abitazione ricevono sul telefono un
promemoria delle bollette da pagare: qualche giorno prima della scadenza, il giorno della
scadenza e il giorno dopo se non è stata pagata. Change OpenSpec `add-promemoria-scadenze`.

## Come si usa

- **Impostazioni → Notifiche → "Attiva notifiche"**: il browser chiede il permesso, poi il
  dispositivo è registrato per l'utente (non per l'abitazione). Si possono attivare più
  dispositivi; "Invia notifica di prova" li raggiunge tutti.
- Su **iPhone/iPad** (iOS 16.4+) le notifiche funzionano solo con la PWA aggiunta alla
  schermata Home e aperta da lì; da Safari la sezione lo spiega.
- Per ogni abitazione: interruttore **"Promemoria bollette"** e **preavviso** di 1, 3 o 7
  giorni (predefinito 3). Valgono solo per chi le imposta.
- **"Esci"** toglie il dispositivo dalle notifiche prima di chiudere la sessione. Offline il
  token viene comunque eliminato appena l'app torna online.
- Toccando la notifica l'app si apre sulla scheda Bollette dell'abitazione giusta. Con l'app
  aperta il promemoria compare come messaggio con il pulsante "Apri".

## Come funziona

- **Dispositivi**: tabella `DispositivoNotifiche` (token FCM univoco, dell'utente). Un token
  registrato da un altro account passa all'ultimo. I token rifiutati da FCM e quelli non
  rinnovati da 270 giorni sono eliminati; l'app rinnova il token a ogni avvio.
- **Calcolo** (`CalcoloPromemoria`, funzione pura): bollette non pagate con importo positivo;
  preavviso se `scadenza − giorni ≤ oggi < scadenza` (un giorno saltato si recupera),
  "scade oggi", "scaduta" una volta entro 7 giorni. Le bollette di un'abitazione sono
  raggruppate in una notifica per membro.
- **Un solo invio**: registro `PromemoriaInviato`, UNIQUE (bolletta, utente, tipo). Le righe
  sono inserite prima dell'invio e cancellate se nessun dispositivo ha ricevuto.
- **Avvio**: Cloud Scheduler chiama `POST /internal/promemoria/esegui` con un token OIDC del
  service account `casa-scheduler`. Il backend accetta solo quel token (issuer Google,
  audience = URL del servizio, email del service account verificata): qualsiasi altro, anche
  un token utente Firebase, riceve 401. Risposta: `{ abitazioni, notifiche, tokenRimossi }`.
- **Invio**: `NotificatoreFcm` (Firebase Admin SDK, credenziali del service account di
  runtime). In locale e nei test `Notifiche:Modalita = Finta` registra i messaggi senza
  inviarli. I messaggi sono **solo "data"** (titolo e testo dentro `data`).
- **Service worker**: `src/casa-sw.js` = `ngsw-worker.js` di Angular + Firebase Messaging
  compat. È registrato con la versione dell'SDK Firebase dell'app nella query, quindi gli
  script compat sono sempre allineati al pacchetto `firebase`. La notifica la mostra
  `onBackgroundMessage`: con il campo `notification` di FCM la mostrerebbe anche
  `ngsw-worker.js` e arriverebbe due volte.

## Configurazione

| Variabile (Cloud Run) | Valore |
|---|---|
| `Notifiche__Modalita` | `Fcm` (obbligatoria; `Finta` in sviluppo) |
| `Scheduler__Audience` | URL del servizio, dalla variabile GitHub `SCHEDULER_AUDIENCE` |
| `Scheduler__ServiceAccount` | `casa-scheduler@gestione-casa-api-516923.iam.gserviceaccount.com` |

Frontend: `vapidKey` in `src/environments/environment*.ts` (chiave pubblica Web Push). Vuota =
la sezione dice "Le notifiche non sono ancora disponibili".

## Da fare a mano (task 0.2, 0.3, 4.2, 6.3)

### Progetto Firebase `gestione-casa-69336`

1. Abilitare l'API Firebase Cloud Messaging:
   `gcloud services enable fcm.googleapis.com --project gestione-casa-69336`
2. Console Firebase → Impostazioni progetto → Cloud Messaging → **Certificati push web** →
   "Genera coppia di chiavi". Copiare la chiave pubblica in `vapidKey` di
   `environment.ts` ed `environment.prod.ts`.
3. Ruolo FCM al service account di runtime di Cloud Run (progetto diverso):
   ```
   gcloud projects add-iam-policy-binding gestione-casa-69336 \
     --member serviceAccount:665297415089-compute@developer.gserviceaccount.com \
     --role roles/firebasecloudmessaging.admin
   ```
   Verifica: `gcloud projects get-iam-policy gestione-casa-69336` mostra il ruolo.

### Progetto GCP `gestione-casa-api-516923`

4. `gcloud services enable cloudscheduler.googleapis.com --project gestione-casa-api-516923`
5. Service account usato solo come identità OIDC (il servizio è pubblico, non serve
   `roles/run.invoker`):
   ```
   gcloud iam service-accounts create casa-scheduler --project gestione-casa-api-516923 \
     --display-name "Cloud Scheduler promemoria"
   ```
6. Variabile GitHub Actions `SCHEDULER_AUDIENCE` = `https://casa-api-665297415089.europe-west1.run.app`.

### Dopo il deploy del backend

7. Job giornaliero (Cloud Scheduler gratuito fino a 3 job per account di fatturazione):
   ```
   gcloud scheduler jobs create http casa-promemoria \
     --project gestione-casa-api-516923 --location europe-west1 \
     --schedule "0 9 * * *" --time-zone "Europe/Rome" \
     --uri https://casa-api-665297415089.europe-west1.run.app/internal/promemoria/esegui \
     --http-method POST \
     --oidc-service-account-email casa-scheduler@gestione-casa-api-516923.iam.gserviceaccount.com \
     --oidc-token-audience https://casa-api-665297415089.europe-west1.run.app \
     --attempt-deadline 120s --max-retry-attempts 3
   ```
   Verifica: console → Cloud Scheduler → "Forza esecuzione" → 200 nei log di Cloud Run.

### Prova su telefono (DEV)

8. Android Chrome e iPhone con la PWA installata: notifica di prova; bolletta con scadenza
   tra 3 giorni + "Forza esecuzione" del job; tocco sulla notifica (si apre Bollette
   dell'abitazione giusta, una sola notifica); logout (il giorno dopo nessun promemoria).

## Rollback

Sospendere il job (`gcloud scheduler jobs pause casa-promemoria ...`) e tornare alla revisione
Cloud Run precedente. Il frontend precedente registra di nuovo `ngsw-worker.js`.
