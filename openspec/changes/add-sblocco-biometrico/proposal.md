# Proposal

## Why

La sessione Google resta attiva sul telefono finché l'utente non esce, quindi
chiunque prenda in mano il dispositivo sbloccato vede subito movimenti, bollette
e membri dell'abitazione. Sullo smartphone serve un modo rapido per proteggere
l'app, senza dover rifare ogni volta il login Google: impronta digitale o Face ID.

## What Changes

- Nuova opzione "Sblocco con impronta / Face ID" nelle Impostazioni, mostrata
  solo su dispositivo mobile con autenticatore biometrico disponibile.
- Attivandola, l'app registra sul dispositivo una credenziale WebAuthn
  dell'autenticatore di piattaforma (con verifica biometrica obbligatoria).
- Con l'opzione attiva l'app chiede la verifica biometrica:
  - a ogni avvio, prima di mostrare dati o chiamare le API protette;
  - al ritorno in primo piano dopo più di 1 minuto in background.
- Schermata di sblocco con "Riprova" e con l'alternativa "Esci e accedi con
  Google" (unico fallback: non c'è un PIN dell'app).
- La preferenza è del singolo dispositivo e dell'utente Firebase che l'ha
  attivata; "Esci" la rimuove.
- Il login Google resta l'unico modo per autenticarsi presso il backend:
  la biometria è un blocco locale dell'app, non sostituisce il token Firebase.
- Nessuna modifica al backend né al database.

## Capabilities

### New Capabilities
- `sblocco-biometrico`: blocco locale dell'app su dispositivo mobile, con
  sblocco tramite biometria del dispositivo (attivazione, richiesta di sblocco,
  fallback, disattivazione).

### Modified Capabilities
- `autenticazione`: il requisito "Sessione persistente sull'app" cambia. Alla
  riapertura, con lo sblocco biometrico attivo, l'app chiede prima la
  verifica. Il logout cancella anche la configurazione di sblocco del dispositivo.

## Impact

- Frontend (`frontend/src/app`): nuovo servizio di sblocco in `core/`, una
  schermata o overlay di sblocco, la voce nelle Impostazioni, l'integrazione
  in `authGuard`, `AppComponent` e il logout.
- Nessuna nuova dipendenza npm: si usano la Web Authentication API del browser
  e `@capacitor/preferences`, già presente.
- WebAuthn richiede un contesto sicuro: funziona su Firebase Hosting (HTTPS)
  e su `localhost`. Le credenziali sono legate al dominio, quindi DEV e
  produzione hanno attivazioni separate.
- Backend, API e database: nessun impatto.
