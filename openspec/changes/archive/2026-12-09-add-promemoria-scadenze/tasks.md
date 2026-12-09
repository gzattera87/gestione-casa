# Tasks

## 0. Spike e infrastruttura

- [ ] 0.1 Spike (branch usa e getta): `casa-sw.js` che importa `ngsw-worker.js` e Firebase Messaging compat (design D9), `getToken` con la registrazione esistente e invio di un messaggio dalla console Firebase. Verifica: notifica ricevuta in background su Android Chrome e su iPhone con PWA installata; la cache di Angular continua a funzionare offline. Annotare l'esito nella PR; se fallisce, rivedere D9 prima di proseguire.
- [ ] 0.2 Progetto Firebase: abilitare l'API "Firebase Cloud Messaging", generare la coppia di chiavi Web Push (VAPID), concedere `roles/firebasecloudmessaging.admin` al service account di runtime di Cloud Run. Verifica: `gcloud projects get-iam-policy gestione-casa-69336` mostra il ruolo.
- [ ] 0.3 Progetto GCP API: abilitare Cloud Scheduler, creare il service account `casa-scheduler`. Documentare tutto in `docs/promemoria-scadenze.md` (stessa forma di `docs/setup-infrastruttura.md`).

## 1. Backend: modello e migration

- [x] 1.1 Entità `DispositivoNotifiche`, `PromemoriaInviato`, enum `PiattaformaPush` e `TipoPromemoria`; colonne `PromemoriaBollette` e `GiorniPreavvisoBollette` su `MembroAbitazione` (D1–D3). Verifica: `dotnet build` verde.
- [x] 1.2 Configurazioni EF: token UNIQUE, check `GiorniPreavvisoBollette IN (1,3,7)`, UNIQUE `(BollettaId, UtenteId, Tipo)`, FK composita su Bolletta con cascade (chiave alternativa `(AbitazioneId, Id)` su `Bolletta` se manca), cascade da Utente e Abitazione.
- [x] 1.3 Migration `AddPromemoriaScadenze`, revisione SQL e applicazione locale. Verifica: `dotnet test` verde; test DB: eliminare una bolletta elimina i suoi `PromemoriaInviato`.

## 2. Backend: dispositivi e preferenze

- [x] 2.1 Endpoint `/api/v1/me/dispositivi` (registrazione con spostamento del token, rimozione da body, elenco senza token, DELETE per Id) in `Casa.Api/Notifiche/DispositiviEndpoints.cs`. Verifica: test "Stesso dispositivo, altro account", "Dispositivo di un altro utente" (404), elenco senza campo `token`.
- [x] 2.2 Endpoint preferenze `GET/PUT /abitazioni/{id}/notifiche/preferenze` come `IModuloAbitazione`. Verifica: test "Preavviso personalizzato", "Preavviso non valido" (400), isolamento (non membro → 404).

## 3. Backend: calcolo e invio

- [x] 3.1 `CalcoloPromemoria.Dovuti` come funzione pura (D4). Verifica: test unitari per "Preavviso", "Scade oggi", "Scaduta" (una sola volta, finestra 7 giorni), "Bolletta pagata", "Bolletta registrata in ritardo", "Conguaglio a credito", "Giorno saltato".
- [x] 3.2 Composizione dei messaggi (D5) con date e importi in `it-IT`. Verifica: test sui testi singolo/plurale/"scade oggi"/"scaduta ieri".
- [x] 3.3 `INotificatorePush` con `NotificatoreFcm` (pacchetto `FirebaseAdmin`) e `NotificatoreFinto`; scelta da `Notifiche:Modalita`. Verifica: build; il finto è usato in `CasaApiFactory`.
- [x] 3.4 `EsecuzionePromemoria` che unisce calcolo, invio per (membro, abitazione), registrazione in `PromemoriaInviato` e rimozione dei token non validi; pulizia dispositivi > 270 giorni. Verifica: test Testcontainers con `FakeTimeProvider` per "Esecuzione ripetuta", "Più bollette", "Dispositivo non più valido", "Membro rimosso".
- [x] 3.5 `POST /api/v1/me/dispositivi/prova`. Verifica: test con il notificatore finto.

## 4. Backend: endpoint interno e Scheduler

- [x] 4.1 Schema di autenticazione `SchedulerOidc` (issuer Google, audience e email configurabili) e rotta `POST /internal/promemoria/esegui` con policy dedicata. Verifica: test con token firmati da una chiave di prova: token Firebase → 401, audience errata → 401, email diversa → 401, token valido → 200.
- [ ] 4.2 Aggiornare `backend.yml` con le variabili `Scheduler__Audience`, `Scheduler__ServiceAccount`, `Notifiche__Modalita=Fcm`; dopo il deploy creare il job Cloud Scheduler (`0 9 * * *`, `Europe/Rome`, OIDC). Verifica: "Forza esecuzione" dalla console → 200 nei log di Cloud Run.

## 5. Frontend

- [x] 5.1 Promuovere lo spike: `src/casa-sw.js` tra gli asset in `angular.json`, `provideServiceWorker('casa-sw.js')`, `vapidKey` negli environment, controllo che la versione compat coincida con `firebase` in `package.json`. Verifica: spec Vitest del controllo versioni; `npm run build` produce `casa-sw.js`.
- [x] 5.2 `core/notifiche.service.ts` (D10): `supportate`, `attiva`, `disattiva`, rinnovo del token all'avvio, `onMessage` con toast. Verifica: spec Vitest con `firebase/messaging` simulato (permesso negato, iOS non standalone, token cambiato → nuova registrazione).
- [x] 5.3 Logout: rimozione del dispositivo prima del `signOut`, senza bloccare se offline. Verifica: spec che controlla l'ordine delle chiamate e lo scenario "Logout senza connessione".
- [x] 5.4 Sezione "Notifiche" in `impostazioni.page`: stato, Attiva/Disattiva, prova, elenco dispositivi rimovibili, preferenze dell'abitazione corrente. Verifica: spec della pagina sui diversi stati.
- [x] 5.5 Apertura dalla notifica: `notificationclick` nel service worker e gestione di `?abitazione=` in `/tabs/bollette` tramite `AbitazioneCorrenteService`. Verifica: spec "Abitazione diversa da quella corrente".

## 6. Verifica integrata

- [x] 6.1 `e2e/notifiche.spec.ts`: con permesso concesso via Playwright e messaging simulato, attivazione e preferenze inviano le chiamate attese. Verifica: `npm run test:e2e` verde.
- [x] 6.2 `dotnet test backend/Casa.sln`, `npm run lint`, `npm run test:unit` verdi.
- [ ] 6.3 Prova manuale su DEV con Android e iPhone: notifica di prova, bolletta con scadenza tra 3 giorni + "Forza esecuzione" del job, click sulla notifica, logout. Annotare l'esito nella PR.
- [x] 6.4 `openspec validate add-promemoria-scadenze --strict` senza errori.

## Workflow follow-up

- Aggiornare `LEGGIMI-OPENSPEC.md` dopo il merge.
- Archiviare con `/opsx:archive add-promemoria-scadenze`.
