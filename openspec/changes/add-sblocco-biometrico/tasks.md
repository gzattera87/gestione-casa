# Tasks

Nessun task di backend o database: la change è solo frontend (design D6).

## 1. Frontend: servizio di sblocco

- [x] 1.1 Creare `core/webauthn.ts` con `creaCredenziale()` e `verificaCredenziale(id)` (D1: challenge casuale, `user.id` casuale, `userVerification: 'required'`, controllo di `rawId` e del flag UV) e con gli helper base64url. Verifica: test Vitest con `navigator.credentials` simulato per create e get riusciti, `NotAllowedError`, `rawId` diverso e flag UV assente.
- [x] 1.2 Creare `core/sblocco-biometrico.service.ts` con i signals `disponibile`, `attivo` e `bloccato`, i metodi `attiva`, `disattiva`, `sblocca`, `blocca` e `attendiSblocco`, la configurazione in Preferences legata all'`uid` (D2) e il rilevamento del dispositivo mobile (D3). Verifica: test Vitest per disponibilità su mobile e desktop e fuori da un contesto sicuro, attivazione riuscita e annullata, config di un altro uid ignorata, `disattiva`.
- [x] 1.3 Aggiungere al servizio il blocco al ritorno dal background con `visibilitychange` e la soglia di 60 s (D4). Verifica: test Vitest con fake timers, dove 59 s non bloccano e 61 s bloccano.
- [x] 1.4 Cancellare la configurazione di sblocco a ogni logout: il servizio reagisce al passaggio di `AuthService.utente()` a `null` (AuthService non si può istanziare sotto jsdom, quindi la logica sta nel servizio di sblocco). Verifica: test Vitest che, dopo il logout, controlla che la chiave `sbloccoBiometrico` non ci sia più in Preferences e che lo sblocco non torni attivo rientrando.

## 2. Frontend: integrazione nel flusso di accesso

- [x] 2.1 In `authGuard`, con sessione valida, fare `await sblocco.attendiSblocco()` prima di restituire `true`; se l'utente esce, rimandare a `/login`. Fare lo stesso in `InvitoPage`, che con una sessione attiva chiama le API senza passare dalla guard. Verifica: aggiornare `auth.guards.spec.ts` in modo che con lo sblocco attivo la guard non si risolva finché non si sblocca, e che senza sblocco attivo passi subito.
- [x] 2.2 Creare `core/sblocco/sblocco.component` come overlay a tutto schermo, con prompt automatico, "Sblocca/Riprova" ed "Esci e accedi con Google" (esce, disattiva, va a `/login`). Montarlo in `app.component.html` con `inert` sull'outlet quando `bloccato()`. Verifica: test Vitest del componente su prompt automatico, errore che mostra "Riprova" e uscita che porta a `/login`.

## 3. Frontend: Impostazioni

- [x] 3.1 Aggiungere in `impostazioni.page` l'`ion-toggle` "Sblocco con impronta / Face ID" nella lista Account, visibile solo se `disponibile()`, che chiama `attiva()` e `disattiva()` e in caso di errore torna su off con un toast (D5). Verifica: test Vitest della pagina sulla visibilità condizionale e sul toggle che torna su off se l'attivazione è annullata.

## 4. Verifica end-to-end e documentazione

- [x] 4.1 Aggiungere `e2e/sblocco-biometrico.spec.ts` con l'autenticatore virtuale WebAuthn di Chromium (CDP `WebAuthn.addVirtualAuthenticator`, `isUserVerified: true`) e sessione Firebase finta messa nello storage, Google bloccato e backend simulato con `page.route`. Deve coprire: attivazione, reload con overlay e nessuna chiamata `/api/v1` prima dello sblocco, sblocco, verifica fallita (`isUserVerified: false`) che mostra "Riprova", uscita. Verifica: `npm run test:e2e` è verde.
- [ ] 4.2 Prova manuale sul deploy DEV (HTTPS) da Android con Chrome e da iPhone con Safari, sia PWA installata sia browser: attivazione, riapertura, ritorno dopo più di 1 minuto, disattivazione, logout. Annotare l'esito nella PR.
- [x] 4.3 Documentare in `docs/sblocco-biometrico.md` (linkato dal servizio) come funziona lo sblocco e il suo limite: è un blocco locale, non protegge da chi analizza il dispositivo. Verifica: la sezione è presente e linkata.
- [x] 4.4 Far girare `npm run lint` e `npm run test:unit` in `frontend/` e verificare che siano verdi.
