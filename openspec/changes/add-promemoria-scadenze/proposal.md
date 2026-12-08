# Proposal

## Why

La scheda Bollette mostra già quali bollette sono in scadenza o scadute, ma solo a chi la
apre. Una bolletta dimenticata costa interessi di mora e, per alcune utenze, solleciti.
I membri dell'abitazione vogliono essere avvisati sul telefono qualche giorno prima della
scadenza, senza dover controllare l'app.

## What Changes

- **Notifiche push con Firebase Cloud Messaging (FCM)** sulla PWA (Android/desktop, e iOS
  16.4+ con la PWA installata sulla schermata Home); la stessa base servirà alle build
  Capacitor future.
- **Registrazione dei dispositivi**: ogni utente può attivare le notifiche su uno o più
  dispositivi; il token FCM è legato all'utente, non all'abitazione. Il logout lo rimuove.
- **Preferenze per abitazione**: ogni membro sceglie se ricevere i promemoria delle
  bollette di ciascuna abitazione e con quanti giorni di preavviso (1, 3 o 7; predefinito 3).
- **Promemoria giornaliero alle 9:00 (ora italiana)**: per ogni bolletta da pagare il
  sistema avvisa i membri interessati al giorno di preavviso, il giorno della scadenza e il
  giorno dopo se è scaduta. Le bollette della stessa abitazione sono raggruppate in una sola
  notifica per membro; ogni promemoria è inviato una volta sola.
- Toccando la notifica l'app si apre sulla scheda Bollette dell'abitazione giusta.
- **Notifica di prova** dalle Impostazioni per verificare che il dispositivo riceva.
- Il job giornaliero è avviato da **Cloud Scheduler** con chiamata autenticata (OIDC) a un
  endpoint interno del backend; nessun job gira dentro Cloud Run tra una richiesta e l'altra.

## Capabilities

### New Capabilities
- `promemoria-scadenze`: registrazione dei dispositivi, preferenze di notifica per
  abitazione, calcolo e invio dei promemoria delle bollette, apertura dalla notifica.

### Modified Capabilities
- `autenticazione`: il logout rimuove anche il dispositivo dalle notifiche (requisito
  aggiunto; "Sessione persistente sull'app" non viene toccato perché già modificato da
  `add-sblocco-biometrico`).

## Impact

- **Infrastruttura**: API FCM abilitata sul progetto Firebase; chiave VAPID web push;
  ruolo FCM al service account di runtime di Cloud Run sul progetto Firebase (progetti
  diversi); service account per Cloud Scheduler e job giornaliero in `europe-west1`.
  Cloud Scheduler: 3 job gratuiti per account di fatturazione.
- **Backend**: entità `DispositivoNotifiche` e `PromemoriaInviato`, colonne di preferenza su
  `MembroAbitazione`, migration EF Core; pacchetto NuGet `FirebaseAdmin`; endpoint utente e
  endpoint interno protetto da OIDC; servizio di calcolo testabile con `TimeProvider` e un
  invio astratto (`INotificatorePush`).
- **Frontend**: `firebase/messaging` (già nel pacchetto `firebase`), service worker
  combinato Angular + FCM, sezione Notifiche in Impostazioni, gestione del click.
- **Test**: xUnit + Testcontainers per il calcolo dei promemoria e gli endpoint; Vitest per
  servizio e pagina; prova manuale su Android e iPhone.
