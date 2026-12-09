# Design

## Context

- Firebase (Auth, Hosting) è nel progetto `gestione-casa-69336`; Cloud Run (`casa-api`,
  `europe-west1`, `min-instances=0`) nel progetto `gestione-casa-api-516923`. Il service
  account di runtime è `665297415089-compute@developer.gserviceaccount.com`.
- La PWA usa `@angular/service-worker` (`ngsw-worker.js`, registrato solo in produzione) e
  il pacchetto `firebase` v13 (che include `firebase/messaging`).
- `Bolletta.Stato(oggi)` calcola Pagata / Da pagare / In scadenza / Scaduta;
  `GiorniPreavvisoScadenza = 7` è solo per la visualizzazione.
- `MembroAbitazione` collega utente e abitazione con il ruolo; la rimozione del membro lo
  cancella.
- `add-sblocco-biometrico` e il logout vivono in `AuthService` / `core/sblocco-config.ts`.

## Goals / Non-Goals

**Goals:**
- Un promemoria affidabile, una sola volta per bolletta, membro e tipo.
- Nessun processo sempre acceso: costo zero a riposo.
- Logica di calcolo indipendente da FCM e dall'orologio (testabile).

**Non-Goals:**
- Notifiche per altri eventi (ricorrenze, soglie, nuovi movimenti, inviti): la tabella e
  il servizio sono pensati per estenderli, ma non fanno parte di questa change.
- E-mail o SMS.
- Push native Capacitor (Android/iOS): arriveranno con le build native, riusando
  dispositivi e backend (`Piattaforma` già prevista).
- Orario di invio scelto dall'utente.

## Decisions

### D1. Dispositivi: tabella `DispositivoNotifiche` (dell'utente)

| Colonna | Tipo | Vincoli |
|---|---|---|
| `Id` | int | PK, IDENTITY |
| `UtenteId` | int | NOT NULL, FK → Utente (Cascade) |
| `Token` | varchar(512) | NOT NULL, UNIQUE (identificativo esterno, mai chiave) |
| `Piattaforma` | smallint | NOT NULL, enum `PiattaformaPush` (Web = 1, Android = 2, Ios = 3) |
| `Descrizione` | varchar(120) | NULL (es. "Chrome su Android", dallo user agent) |
| `UltimoUsoIl` | timestamptz | NOT NULL (aggiornato a ogni registrazione) |
| `CreatoIl`, `ModificatoIl` | timestamptz | audit |

Non è un dato di dominio dell'abitazione: non implementa `IDiAbitazione`. Registrare un
token già presente per un altro utente lo **sposta** all'utente corrente (stesso telefono,
altro account). Token rifiutati da FCM come `UNREGISTERED`/`INVALID_ARGUMENT` vengono
cancellati. Dispositivi non aggiornati da 270 giorni vengono eliminati dal job.

### D2. Preferenze su `MembroAbitazione`

| Colonna | Tipo | Vincoli |
|---|---|---|
| `PromemoriaBollette` | boolean | NOT NULL default true |
| `GiorniPreavvisoBollette` | smallint | NOT NULL default 3, `IN (1, 3, 7)` |

Sono preferenze del singolo membro in quella abitazione: spariscono quando il membro esce.
Predefinito attivo: chi non ha registrato dispositivi non riceve comunque nulla.

### D3. Registro `PromemoriaInviato`

| Colonna | Tipo | Vincoli |
|---|---|---|
| `Id` | int | PK, IDENTITY |
| `AbitazioneId` | int | NOT NULL, FK → Abitazione (Cascade) |
| `BollettaId` | int | NOT NULL, FK composita `(AbitazioneId, BollettaId)` → Bolletta, Cascade |
| `UtenteId` | int | NOT NULL, FK → Utente (Cascade) |
| `Tipo` | smallint | NOT NULL, enum `TipoPromemoria` (Preavviso = 1, Scadenza = 2, Scaduta = 3) |
| `InviatoIl` | timestamptz | NOT NULL |
| `CreatoIl`, `ModificatoIl` | timestamptz | audit |

UNIQUE `(BollettaId, UtenteId, Tipo)`. Serve l'idempotenza: se Cloud Scheduler ripete la
chiamata o il job viene lanciato due volte, nessun doppione. Richiede la chiave alternativa
`(AbitazioneId, Id)` su `Bolletta` (da aggiungere se assente).

### D4. Regole di calcolo (funzione pura)

`CalcoloPromemoria.Dovuti(oggi, bollette, membri, giàInviati)` restituisce, per ogni
coppia (membro con `PromemoriaBollette`, bolletta non pagata con importo > 0):
- **Preavviso** se `oggi >= DataScadenza − GiorniPreavviso` e `oggi < DataScadenza`;
- **Scadenza** se `oggi == DataScadenza`;
- **Scaduta** se `oggi > DataScadenza` e `oggi <= DataScadenza + 7` (una sola volta,
  il primo giorno utile; dopo una settimana non si recupera più);
escludendo i tipi già inviati. Usare `>=` invece di `==` per il preavviso fa recuperare
un giorno saltato (es. job fallito) senza duplicare. Una bolletta creata il giorno stesso
della scadenza riceve solo "Scadenza". Bollette a credito escluse.

`oggi` = data in `Europe/Rome` (helper `Calendario.OggiItalia`, creato in
`add-movimenti-ricorrenti` o qui se non c'è ancora).

### D5. Composizione dei messaggi

Una notifica per (membro, abitazione) per esecuzione:
- 1 bolletta: titolo "Bolletta in scadenza · Casa Milano" ("Bolletta scaduta · Casa Milano"
  se è scaduta), testo "Luce casa: 118,60 € entro mercoledì 20/01" (oppure "scade oggi",
  "scaduta ieri"; se il promemoria di scaduta arriva più tardi, ad esempio dopo un giorno
  saltato, "scaduta mercoledì 20/01").
- più bollette: titolo "3 bollette da pagare · Casa Milano", testo con la più urgente
  (scadenza più vicina) e "e altre 2" ("e un'altra" con due bollette).
- Date e importi formattati a mano in italiano (`ComposizionePromemoria`): il backend gira
  con `InvariantGlobalization`, senza le culture ICU.
- Dati: `{ tipo: "bollette", abitazioneId, url: "/tabs/bollette?abitazione={id}" }`, più
  `titolo` e `testo` (vedi D9: il messaggio FCM è solo "data", senza campo `notification`).
- Inviata a tutti i dispositivi del membro con `SendEachForMulticastAsync`; registrata in
  `PromemoriaInviato` solo se almeno un invio è riuscito.
- Nessun dato sensibile oltre nome utenza, importo e data (appaiono sulla schermata di
  blocco: scelta accettata, è il senso del promemoria).

### D6. Invio: `INotificatorePush` + Firebase Admin

`INotificatorePush.InviaAsync(IReadOnlyList<string> token, MessaggioPush m, ct)` →
esito per token. Implementazione `NotificatoreFcm` con `FirebaseAdmin`
(`FirebaseApp.Create(new AppOptions { ProjectId = Firebase:ProjectId, Credential =
GoogleCredential.GetApplicationDefault() })`). Su Cloud Run le credenziali sono quelle del
service account di runtime, che riceve sul **progetto Firebase** il ruolo
`roles/firebasecloudmessaging.admin`. In locale e nei test: `NotificatoreFinto` che
registra i messaggi (configurazione `Notifiche:Modalita = Finta`).

### D7. Trigger: Cloud Scheduler → endpoint interno con OIDC

- Job `casa-promemoria`, cron `0 9 * * *`, fuso `Europe/Rome`, `POST
  https://casa-api-…run.app/internal/promemoria/esegui`, autenticazione OIDC con il service
  account `casa-scheduler@gestione-casa-api-516923.iam.gserviceaccount.com`, audience =
  URL del servizio. Retry: 3 tentativi.
- Il servizio Cloud Run resta pubblico (serve alla PWA): la verifica è nel backend. Lo
  schema di autenticazione `SchedulerOidc` valida il token Google (issuer
  `https://accounts.google.com`, audience configurata in `Scheduler:Audience`, claim
  `email` == `Scheduler:ServiceAccount` ed `email_verified`). Rotta fuori da `/api/v1`,
  policy dedicata; i token Firebase non sono accettati.
- Il job elabora tutte le abitazioni con bollette non pagate e scadenza in
  `[oggi − 7, oggi + 7]`, abitazione per abitazione, e risponde con un riepilogo
  `{ abitazioni, notifiche, tokenRimossi }`. Durata attesa < 10 s; timeout richiesta 120 s.
- In futuro lo stesso endpoint potrà chiamare anche la generazione delle ricorrenze.

*Alternative*: Cloud Run Jobs (scartata: secondo artefatto da costruire e deployare);
Cloud Functions schedulate nel progetto Firebase (scartata: altro runtime e altro accesso
al DB); timer dentro l'API (scartato: con `min-instances=0` non gira).

### D8. Endpoint

| Metodo | Path | Request | Response |
|---|---|---|---|
| POST | `/api/v1/me/dispositivi` | `{ token, piattaforma, descrizione? }` | 204 |
| POST | `/api/v1/me/dispositivi/rimozione` | `{ token }` | 204 (anche se non esiste) |
| GET | `/api/v1/me/dispositivi` | – | 200 `[{ id, piattaforma, descrizione, ultimoUsoIl }]` (senza token) |
| DELETE | `/api/v1/me/dispositivi/{id}` | – | 204 / 404 se di un altro utente |
| POST | `/api/v1/me/dispositivi/prova` | – | 200 `{ inviati, falliti }` |
| GET | `/api/v1/abitazioni/{abitazioneId}/notifiche/preferenze` | – | 200 `{ promemoriaBollette, giorniPreavviso }` |
| PUT | `/api/v1/abitazioni/{abitazioneId}/notifiche/preferenze` | `{ promemoriaBollette, giorniPreavviso }` | 200 |
| POST | `/internal/promemoria/esegui` | – (OIDC Scheduler) | 200 riepilogo |

Il token viaggia nel body, mai in URL (finirebbe nei log).

### D9. Frontend: service worker combinato

FCM web ha bisogno di un service worker che gestisca l'evento `push`; Angular ne registra
già uno (`ngsw-worker.js`) e una pagina può averne uno solo per scope. Si crea
`src/casa-sw.js`, copiato tra gli asset, che fa:

```js
importScripts('./ngsw-worker.js');
const p = new URL(self.location.href).searchParams;       // versione e config dalla query
importScripts(`https://www.gstatic.com/firebasejs/${p.get('firebase')}/firebase-app-compat.js`,
              `https://www.gstatic.com/firebasejs/${p.get('firebase')}/firebase-messaging-compat.js`);
firebase.initializeApp({ apiKey, projectId, messagingSenderId, appId });  // da p
firebase.messaging().onBackgroundMessage((m) =>            // messaggi solo "data"
  self.registration.showNotification(m.data.titolo, { body: m.data.testo, tag, data: { url } }));
self.addEventListener('notificationclick', …) // postMessage all'app aperta + focus, o apre data.url
```

**Messaggi solo "data".** `ngsw-worker.js`, importato nello stesso worker, mostra già una
notifica per ogni evento `push` con `notification.title`. Il payload web di FCM ha
proprio quel campo, quindi con un messaggio FCM con `notification` ogni promemoria
arriverebbe due volte (una da ngsw, una dall'SDK Firebase). Il backend invia quindi solo
`data` (con `titolo` e `testo`, vedi D5), e la notifica la mostra `onBackgroundMessage`,
che ngsw ignora. Con l'app in primo piano `onMessage` riceve gli stessi dati (toast di D10).
Al tocco, se l'app è già aperta il worker le manda `{ tipo: 'casa-apri', url }` e la porta
in primo piano: l'app naviga senza ricaricarsi. Altrimenti apre una nuova finestra su `url`.

**Versione degli script compat.** Deve coincidere con quella del pacchetto `firebase`.
Invece di uno script di build, `provideServiceWorker(urlServiceWorker(), …)` registra
`casa-sw.js?firebase=<SDK_VERSION>&apiKey=…&projectId=…&messagingSenderId=…&appId=…`.
`SDK_VERSION` (da `firebase/app`) è la versione dell'SDK incluso nell'app. Così:
- la versione compat è sempre allineata;
- un aggiornamento del pacchetto cambia l'URL e quindi aggiorna il worker;
- la configurazione pubblica segue l'ambiente (`environment*.ts`) senza duplicarla nel file.

Uno spec Vitest confronta il parametro con `firebase/package.json`.

`getToken(messaging, { vapidKey, serviceWorkerRegistration })` usa la registrazione
esistente. Il primo task è uno **spike** che verifica su Android Chrome e su iPhone (PWA
installata) tre cose:
- la combinazione dei due worker;
- che la notifica arrivi una volta sola;
- che i messaggi solo "data" arrivino in background.

*Alternativa*: `SwPush` di Angular con Web Push "puro" e VAPID nostro (scartata: dovremmo
implementare cifratura e invio Web Push nel backend; FCM lo fa e servirà anche per le
build native).

### D10. Frontend: servizio e Impostazioni

`core/notifiche.service.ts`:
- `supportate` (signal): `isSupported()` di `firebase/messaging`, contesto sicuro, e su iOS
  solo in modalità standalone (PWA installata); altrimenti la sezione spiega come installare.
- `attiva()`: chiamata solo da un gesto (pulsante) → `Notification.requestPermission()` →
  `getToken` → `POST /me/dispositivi`; salva in Preferences `notifiche.token`.
- All'avvio, se il permesso è `granted`, rinnova il token (cambia nel tempo) e lo
  ri-registra se diverso.
- `disattiva()` e logout: `POST /me/dispositivi/rimozione` + `deleteToken()`, prima del
  `signOut` (dopo non ci sarebbe più il token Firebase per chiamare l'API).
- `onMessage` in primo piano: toast con pulsante "Apri".
- Click su notifica / `?abitazione=` in rotta: `AbitazioneCorrenteService` seleziona
  l'abitazione se l'utente ne è membro, poi apre la scheda Bollette.

Impostazioni → sezione "Notifiche": stato del dispositivo ("Attive su questo dispositivo",
"Bloccate dal browser: abilitale dalle impostazioni del sito", "Installa l'app sulla
schermata Home per riceverle su iPhone"), pulsante Attiva/Disattiva, "Invia notifica di
prova", e per l'abitazione corrente toggle "Promemoria bollette" + preavviso 1/3/7 giorni.

## Risks / Trade-offs

- [iOS: push solo da PWA installata, iOS 16.4+] → messaggio esplicativo in Impostazioni.
- [Service worker combinato fragile agli aggiornamenti di Angular/Firebase] → spike
  iniziale, test che verifica l'allineamento delle versioni, e2e che controlla la
  registrazione di `casa-sw.js`.
- [Endpoint interno esposto su Internet] → validazione OIDC stretta (audience + email del
  service account) e test negativi (token Firebase, audience errata, nessun token → 401).
- [Token FCM obsoleti] → pulizia su errore FCM e dopo 270 giorni senza rinnovo.
- [Scheduler fallisce un giorno] → regola `>=` del preavviso e finestra di 7 giorni per
  "Scaduta" recuperano il giorno dopo.
- [Cold start Cloud Run alle 9:00] → irrilevante per un promemoria.

## Migration Plan

1. Infrastruttura (manuale, documentata in `docs/promemoria-scadenze.md`): API FCM,
   chiave VAPID, ruolo FCM al service account di runtime sul progetto Firebase, service
   account `casa-scheduler` usato solo come identità OIDC (il servizio è pubblico, quindi
   non serve `roles/run.invoker`), job Cloud Scheduler (creato **dopo** il deploy del backend).
2. Migration `AddPromemoriaScadenze`: `DispositivoNotifiche`, `PromemoriaInviato`, colonne su
   `MembroAbitazione` con default (nessun backfill).
3. Deploy backend con le nuove variabili (`Scheduler__Audience`,
   `Scheduler__ServiceAccount`, `Notifiche__Modalita=Fcm`) in `backend.yml`.
4. Deploy PWA (nuovo service worker: al primo avvio sostituisce `ngsw-worker.js`).
5. Rollback: sospendere il job Scheduler, revisione Cloud Run precedente; il vecchio
   frontend torna a registrare `ngsw-worker.js`.
