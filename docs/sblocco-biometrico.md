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
  - all'apertura;
  - al ritorno in primo piano dopo un'assenza più lunga del **tempo di blocco**.
- Il tempo di blocco si sceglie sotto l'interruttore, alla voce **Blocca dopo**:
  Subito, 1, 5, 15 o 30 minuti. Il predefinito è 5 minuti. Spegnendo lo sblocco
  la scelta si perde.
- Se il telefono scarica l'app dalla memoria mentre è in background e la
  riapri entro il tempo di blocco, la biometria non viene chiesta.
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
- **Uscita in background.** Se l'app è sbloccata, l'istante di uscita si salva
  in `localStorage` alla chiave `sbloccoNascostoIl`, così sopravvive a una
  ricarica. Ricaricare la pagina mentre è visibile non conta come uscita, e
  nemmeno il prompt biometrico di sistema.
- **Avvio.** `authGuard` (e la pagina d'invito) attendono lo sblocco: prima della
  verifica non parte nessuna chiamata a `/api/v1`.
- Il codice è in `frontend/src/app/core/`: `webauthn.ts`,
  `sblocco-biometrico.service.ts`, `sblocco-config.ts` e `sblocco/`.

## Limiti

- **Non è una protezione crittografica dei dati.** La firma WebAuthn non viene
  verificata da un server e il token Firebase resta nello storage del browser.
  Il blocco ferma chi usa l'app dal telefono sbloccato, non chi può analizzare
  il dispositivo o modificare la pagina con gli strumenti di sviluppo.
- **Chiusura e riapertura.** Il web non distingue un'app chiusa dal
  multitasking da una scaricata dal sistema: se la riapri entro il tempo di
  blocco la biometria non viene chiesta. Con **Subito** viene chiesta sempre.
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
