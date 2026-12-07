# Design

## Context

- Il frontend è una PWA Ionic/Angular. Capacitor è configurato
  (`capacitor.config.ts`), ma non ci sono ancora le piattaforme `android/` e
  `ios/`: oggi "mobile" significa la PWA aperta o installata dal browser.
- `AuthService` (`frontend/src/app/core/auth.service.ts`) ripristina la sessione
  Firebase da IndexedDB. `authGuard` attende `auth.pronto` e lascia passare se
  `autenticato()`.
- `authInterceptor` aggiunge il Bearer token a ogni chiamata verso `apiUrl`.
- Per gli stati locali si usa già `@capacitor/preferences`, che sul web usa
  `localStorage` (vedi `core/invito-in-sospeso.ts`).
- I test e2e girano in Playwright con il profilo Chromium "Pixel 7".

## Goals / Non-Goals

**Goals:**
- Un blocco locale dell'app con verifica biometrica del dispositivo, solo lato
  frontend.
- Nessuna API protetta chiamata e nessun dato mostrato prima dello sblocco a
  freddo.

**Non-Goals:**
- Login senza Google (passkey verificate dal server, custom token Firebase).
- Plugin biometrici nativi Capacitor: si valuteranno con le build native.
- Un PIN o una password dell'app come alternativa: l'alternativa è uscire e
  rientrare con Google.
- Cifrare il token Firebase salvato nel browser.

## Decisions

### D1. WebAuthn come verifica locale, senza backend
Attivazione: `navigator.credentials.create()` con
- `authenticatorSelection: { authenticatorAttachment: 'platform', userVerification: 'required', residentKey: 'discouraged' }`;
- `rp: { name: 'Casa' }`, con l'`id` predefinito uguale all'host corrente;
- `user.id` uguale a 16 byte casuali (non il Firebase UID, che non deve uscire
  dal dispositivo);
- `challenge` casuale e `attestation: 'none'`;
- `pubKeyCredParams` con ES256 (-7) e RS256 (-257).

Sblocco: `navigator.credentials.get()` con `allowCredentials: [{ id, type: 'public-key' }]`,
`userVerification: 'required'` e una challenge casuale. Lo sblocco riesce se la
promise si risolve con una credenziale che ha lo stesso `rawId` e il flag UV
attivo (bit 2 di `authenticatorData[32]`).

La firma non viene verificata da un server: in questo modello di minaccia la
biometria è un cancello dell'interfaccia contro chi ha in mano il telefono
sbloccato. Il sistema operativo fa comunque la verifica biometrica.

*Alternative*: un plugin Capacitor nativo (scartato: non ci sono build native);
passkey verificate dal backend (scartato: serve solo un blocco locale, e
richiederebbe tabelle, endpoint e custom token Firebase).

### D2. Configurazione in Preferences
- Chiave: `sbloccoBiometrico`.
- Valore: JSON `{ uid: string, credentialId: string (base64url), attivatoIl: string (ISO) }`.
- Lo sblocco è attivo solo se `uid` corrisponde a quello dell'utente Firebase
  corrente; altrimenti la configurazione viene ignorata.
- Al logout (quando `AuthService.utente()` diventa `null`) il servizio di sblocco cancella la chiave. La chiave e la funzione che la cancella stanno in `core/sblocco-config.ts`. La credenziale resta nel portachiavi
  del dispositivo: WebAuthn non permette di cancellarla dal web. Non dà accesso
  a niente ed è un effetto accettato.

### D3. `SbloccoBiometricoService` in `core/`
Signals:
- `disponibile`: dispositivo mobile + `isSecureContext` +
  `PublicKeyCredential.isUserVerifyingPlatformAuthenticatorAvailable()`;
- `attivo`: esiste una configurazione valida per l'utente corrente;
- `bloccato`.

Metodi: `attiva()`, `disattiva()`, `sblocca()`, `attendiSblocco(): Promise<void>`
e `blocca()`.

Rilevamento del dispositivo mobile: `navigator.userAgentData?.mobile`, con
fallback sulla regex `Android|iPhone|iPad|iPod` dello user agent, più il caso
iPadOS (`MacIntel` con `maxTouchPoints > 1`). È un'euristica: un falso negativo
nasconde solo l'opzione.

### D4. Dove si applica il blocco
- **Avvio a freddo**: `authGuard`, dopo `auth.pronto` e con sessione valida,
  chiama `await sblocco.attendiSblocco()`. La rotta `tabs` non si attiva, e
  quindi nessuna pagina chiama le API, finché lo sblocco non riesce o l'utente
  non esce. Anche `AbitazioneCorrenteService` e gli altri caricamenti partono
  dalle pagine sotto `tabs`. `AmbienteService.carica()` chiama solo `/health`,
  che è pubblico.
- **Overlay**: `SbloccoComponent` (`core/sblocco/`) è montato in
  `app.component.html` e mostrato quando `bloccato()`. È a tutto schermo e
  opaco; mentre è visibile, `ion-router-outlet` riceve `inert`. Lo stesso
  overlay serve all'avvio e al ritorno dal background, e la pagina sotto resta
  montata.
- **Background**: con `document.visibilitychange`, si registra l'ora quando la
  pagina diventa `hidden`. Quando torna `visible`, se sono passati più di
  60 000 ms e lo sblocco è attivo, si chiama `blocca()`. Sotto Capacitor
  l'evento arriva lo stesso nella WebView.
- **Prompt automatico**: alla comparsa dell'overlay si chiama subito
  `sblocca()`. Se iOS Safari rifiuta la chiamata senza un gesto dell'utente
  (`NotAllowedError`), l'overlay mostra il pulsante "Sblocca", che è comunque
  sempre presente.

### D5. Interfaccia
- In Impostazioni, nella lista "Account", c'è un `ion-toggle` "Sblocco con
  impronta / Face ID", visibile solo se `disponibile()`. Attivandolo si chiama
  `attiva()`. In caso di errore il toggle torna su off e compare un toast.
- L'overlay mostra il logo, il testo "Casa è bloccata", i pulsanti "Sblocca" e
  "Riprova" e il link "Esci e accedi con Google".

### D6. Backend e database
Nessuna modifica: niente tabelle, endpoint o migration EF Core.

## Risks / Trade-offs

- [La sicurezza è solo lato client: con gli strumenti di sviluppo si può
  aggirare l'overlay, e il token Firebase resta in IndexedDB] → È accettato per
  un'app personale. Il blocco protegge da chi usa l'interfaccia, non da chi
  analizza il dispositivo. Va scritto nella documentazione del frontend, in modo
  che non si presenti come una protezione forte.
- [iOS Safari può non mostrare il prompt senza un gesto dell'utente] → C'è il
  pulsante "Sblocca" come fallback (D4).
- [L'utente cancella i dati del sito o la credenziale] → Sparita la
  configurazione, l'app si comporta come prima. Se manca solo la credenziale,
  la verifica fallisce e resta "Esci e accedi con Google".
- [Il rilevamento del dispositivo mobile è impreciso] → Al massimo l'opzione
  non compare su un dispositivo insolito. Non ha effetti sulla sicurezza.
- [Credenziali orfane nel portachiavi a ogni riattivazione] → Sono innocue e
  l'utente può gestirle dalle impostazioni del sistema operativo.

## Migration Plan

Si tratta solo di un deploy del frontend: chi non attiva l'opzione non vede
differenze. Per il rollback basta ridistribuire la versione precedente. Una
chiave `sbloccoBiometrico` rimasta in Preferences viene ignorata.
