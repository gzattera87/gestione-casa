# Sblocco con impronta / Face ID

Sullo smartphone l'app può chiedere impronta digitale o Face ID prima di mostrare
i dati. È un **blocco locale dell'app**: il login vero resta quello Google, e il
backend non ne sa nulla.

## Come si usa

- In **Impostazioni → Account**, "Sblocco con impronta / Face ID" si accende con
  l'interruttore. Il telefono chiede subito la biometria. Se la verifica viene
  annullata o fallisce, l'opzione resta spenta.
- L'opzione compare solo su smartphone o tablet, in HTTPS (o `localhost`) e
  con biometria configurata nel sistema.
- Con l'opzione attiva l'app chiede la biometria:
  - a ogni apertura;
  - al ritorno in primo piano dopo più di 60 secondi in background.
- Se la verifica non riesce, la schermata di blocco offre **Riprova** oppure
  **Esci e accedi con Google**. Uscire chiude la sessione e spegne lo sblocco.
- "Esci" dalle Impostazioni spegne anche lo sblocco.
- Lo sblocco vale solo per quel dispositivo e per quell'account. DEV e
  produzione sono domini diversi e vanno attivati separatamente.

## Come funziona

- **Attivazione.** Si registra una credenziale WebAuthn dell'autenticatore di
  piattaforma, con `userVerification: 'required'`. Sul dispositivo, in
  `Preferences` alla chiave `sbloccoBiometrico`, si salvano l'id della
  credenziale e il Firebase UID dell'utente.
- **Sblocco.** `navigator.credentials.get()` chiede al sistema la verifica.
  Lo sblocco riesce se torna la stessa credenziale con il flag "user verified".
- **Avvio.** `authGuard` (e la pagina d'invito) attendono lo sblocco: prima della
  verifica non parte nessuna chiamata a `/api/v1`.
- Il codice è in `frontend/src/app/core/`: `webauthn.ts`,
  `sblocco-biometrico.service.ts`, `sblocco-config.ts` e `sblocco/`.

## Limiti

- **Non è una protezione crittografica dei dati.** La firma WebAuthn non viene
  verificata da un server e il token Firebase resta nello storage del browser.
  Il blocco ferma chi usa l'app dal telefono sbloccato, non chi può analizzare
  il dispositivo o modificare la pagina con gli strumenti di sviluppo.
- **iOS Safari** a volte non mostra il prompt senza un tocco dell'utente. In quel
  caso basta premere **Sblocca**.
- **Credenziali rimaste sul telefono.** Disattivando lo sblocco la credenziale
  resta nel portachiavi del sistema, perché il web non può cancellarla. Non dà
  accesso a nulla e si può rimuovere dalle impostazioni del telefono.

## Test

- `npm run test:unit` contiene i test del servizio, dell'overlay, della guard e
  delle Impostazioni.
- `npx playwright test e2e/sblocco-biometrico.spec.ts` usa l'autenticatore
  virtuale WebAuthn di Chromium, con una sessione Firebase e un backend simulati.
