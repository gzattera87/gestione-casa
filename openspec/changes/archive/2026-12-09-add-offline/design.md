# Design

## Context

- PWA Ionic/Angular con `@angular/service-worker`: `ngsw-config.json` mette in cache la
  shell (prefetch) e ha un `dataGroup` "api" con strategia `freshness` (timeout 10 s,
  maxAge 1 giorno) su `https://*.run.app/api/**`. Il service worker è attivo solo in
  produzione.
- `AuthService` ripristina la sessione Firebase da IndexedDB: funziona offline finché non
  serve un nuovo token; `getIdToken()` offline restituisce il token in cache se non è
  scaduto, altrimenti fallisce.
- `authInterceptor` aggiunge il Bearer token; `core/errori.ts` traduce i ProblemDetails.
- `AbitazioneCorrenteService` legge le abitazioni da `GET /me` e ricorda l'ultima in
  Preferences.
- Movimenti: `MovimentiService`, `MovimentiPage` (mese, filtri, totali dal server),
  `MovimentoModaleComponent` (categorie e modalità caricate all'apertura).
- `add-promemoria-scadenze` sostituisce il service worker con `casa-sw.js` che importa
  `ngsw-worker.js`: la shell offline resta gestita da Angular.

## Goals / Non-Goals

**Goals:**
- Non perdere mai un movimento inserito, con o senza rete.
- Esattamente una registrazione lato server per ogni movimento inserito offline.
- Comportamento prevedibile e visibile: l'utente sa sempre cosa non è ancora sincronizzato.

**Non-Goals:**
- Modifica/eliminazione offline di dati già sul server e relativa risoluzione dei
  conflitti.
- Bollette, pagamenti, anagrafiche, inviti, dashboard offline (dashboard: solo l'ultima
  versione in cache, sola lettura).
- Background Sync API (non supportata su iOS): la sincronizzazione avviene ad app aperta.
- Cifratura della cache locale (stesso livello di protezione del token Firebase già in
  IndexedDB; lo sblocco biometrico copre l'accesso all'interfaccia).

## Decisions

### D1. Idempotenza lato server: `Movimento.ChiaveClient`

| Colonna | Tipo | Vincoli |
|---|---|---|
| `ChiaveClient` | uuid | NULL; indice UNIQUE `(AbitazioneId, ChiaveClient)` filtrato sui non NULL |

È un identificativo esterno generato dal client (`crypto.randomUUID()`), mai PK o FK, come
consentito dalle convenzioni. `MovimentoRichiesta` riceve `chiaveClient?`. In
`POST /movimenti`:
- se esiste già un movimento dell'abitazione con quella chiave → **200** con il movimento
  esistente (non 201), senza confrontare il resto del body: la chiave identifica il
  tentativo, non il contenuto;
- inserimento concorrente con la stessa chiave → la violazione dell'indice UNIQUE viene
  intercettata, si rilegge e si risponde 200.
In `PUT` la chiave è ignorata. Anche i salvataggi online inviano la chiave: un doppio tocco
su "Salva" o un retry dopo timeout non duplicano più il movimento.

*Alternativa*: header `Idempotency-Key` con tabella delle richieste (scartata: più
generale ma serve solo per i movimenti, e la colonna rende il vincolo verificabile dal DB).

### D2. Archivio locale: IndexedDB con wrapper minimo

`core/offline/archivio-locale.ts`: un database `casa-offline` per utente Firebase
(`casa-offline-{uid}`) con due object store:
- `cache` — chiave `"{abitazioneId}:{risorsa}"` (es. `12:categorie`, `12:movimenti:2027-01`,
  `12:bollette:2027`), valore `{ dati, salvatoIl }`;
- `coda` — chiave `chiaveClient`, valore `OperazioneInCoda` (D4), indice su `creatoIl`.

Wrapper Promise di ~80 righe su `indexedDB.open` (niente `idb` o Dexie: due store, poche
operazioni). Il database per uid evita che un altro account sullo stesso dispositivo veda
dati o code altrui; al logout confermato si cancella il database dell'utente.

### D3. Cache esplicita dei dati letti

`CacheDatiService.leggi<T>(chiave, caricaDalServer)`:
- online: chiama il server; in caso di successo salva in cache e restituisce
  `{ dati, origine: 'server' }`;
- offline o errore di rete/timeout (8 s): restituisce la cache, se c'è,
  `{ dati, origine: 'cache', salvatoIl }`; altrimenti rilancia l'errore.
Usata da categorie, modalità, utenze, movimenti del mese, bollette e `GET /me`. I servizi
esistenti mantengono la loro firma; le pagine leggono `origine` per il banner. Si mettono
in cache gli ultimi 6 mesi di movimenti consultati per abitazione (i più vecchi si
eliminano). Si rimuove il `dataGroup` "api" da `ngsw-config.json`: due cache sovrapposte
renderebbero imprevedibile quale dato si vede.

### D4. Coda delle operazioni

```ts
interface OperazioneInCoda {
  chiaveClient: string;            // = MovimentoRichiesta.chiaveClient
  abitazioneId: number;
  tipo: 'creaMovimento';           // estendibile in futuro
  richiesta: MovimentoRichiesta;   // body completo, con chiaveClient
  anteprima: { categoriaNome?, modalitaNome, modalitaDestinazioneNome? }; // per l'elenco offline
  stato: 'InAttesa' | 'InInvio' | 'DaCorreggere';
  errore?: { status: number; messaggio: string; campi?: Record<string, string> };
  tentativi: number;
  prossimoTentativoIl?: string;
  creatoIl: string;
}
```

Il modale movimento, alla pressione di "Salva":
- online → `POST` con `chiaveClient` (D1) come oggi; se fallisce per rete/timeout, la
  richiesta va in coda invece di mostrare un errore ("Salvato sul dispositivo, verrà
  inviato appena possibile");
- offline (`navigator.onLine === false`) → direttamente in coda.
Un movimento in coda si può modificare (aggiorna `richiesta`, stessa chiave) o eliminare
(rimozione dalla coda) finché è `InAttesa` o `DaCorreggere`.

### D5. Sincronizzatore

`SincronizzazioneService`, avviato dopo lo sblocco/autenticazione:
- trigger: evento `online`, `visibilitychange` → visibile, avvio app, "Sincronizza ora",
  timer per il prossimo tentativo;
- un solo ciclo per volta (lock in memoria + `navigator.locks` se disponibile, per più
  schede aperte);
- elabora la coda in ordine di `creatoIl`, un'operazione alla volta, `InInvio` → esito:
  - 200/201 → rimuove dalla coda, aggiorna la cache del mese, notifica le pagine;
  - 0 / timeout / 5xx / 429 → torna `InAttesa`, backoff 5 s, 30 s, 2 min, 10 min (massimo),
    si interrompe il ciclo (inutile insistere sulle successive);
  - 401 → `getIdToken(true)`; se fallisce perché offline → come rete; se la sessione non è
    più valida → stop, la coda resta e verrà inviata dopo il nuovo login dello stesso uid;
  - 400 / 404 / 409 / 422 → `DaCorreggere` con il ProblemDetails, si passa alla successiva.
- Le operazioni `InInvio` trovate all'avvio (app chiusa durante l'invio) tornano
  `InAttesa`: grazie a D1 un nuovo invio non duplica.
- Gli avvisi soglia restituiti dai movimenti sincronizzati vengono raccolti e mostrati in
  un unico toast a fine ciclo.

### D6. Interfaccia

- Intestazione: chip "Offline" quando `navigator.onLine` è falso o l'ultima chiamata è
  fallita per rete; chip "3 da sincronizzare" (con spinner durante l'invio) che apre il
  pannello della coda.
- Scheda Movimenti: sezione in cima "Da sincronizzare" con i movimenti del mese in coda
  (icona nuvola), esclusi dai totali, che restano quelli del server con la nota "esclusi 2
  movimenti non sincronizzati"; i `DaCorreggere` in rosso con il messaggio e le azioni
  "Correggi" e "Scarta".
- Banner con data dei dati quando l'origine è la cache.
- Azioni che richiedono il server (nuova bolletta, pagamento, anagrafiche, inviti,
  modifica di un movimento sincronizzato) disabilitate offline con "Serve la connessione".
- Logout con coda non vuota → alert "Hai N movimenti non sincronizzati: uscendo verranno
  persi" con "Sincronizza e esci" (se online), "Esci comunque", "Annulla".

### D7. Abitazioni e membri

Ogni operazione porta il suo `abitazioneId` e viene inviata a quella rotta anche se nel
frattempo l'utente ha cambiato abitazione corrente. Se l'utente non è più membro, il server
risponde 404 → `DaCorreggere` con "Non sei più membro di Casa al mare": l'unica azione è
"Scarta" (o copiare i dati in un'altra abitazione con "Registra in…", che crea una nuova
operazione con nuova chiave).

## Risks / Trade-offs

- [Anagrafiche disattivate o modificate mentre si è offline] → il server rifiuta (400) e
  la riga va "Da correggere"; nessun dato perso.
- [Token Firebase scaduto offline] → `getIdToken` usa il token in cache se valido; se è
  scaduto la coda attende la rete, l'inserimento offline continua a funzionare.
- [Dati locali sul dispositivo (movimenti, importi)] → stesso livello di protezione del
  token già salvato; database separato per utente e cancellato al logout.
- [Storage eliminato dal browser (iOS può svuotare i dati di siti non usati da 7 giorni;
  meno per le PWA installate)] → `navigator.storage.persist()` richiesto all'attivazione;
  limite dichiarato nella documentazione.
- [Totali offline incompleti] → i movimenti in coda sono esplicitamente esclusi e
  segnalati, invece di mescolare dati locali e del server.

## Migration Plan

1. Migration `AddChiaveClientMovimento`: colonna nullable + indice univoco filtrato.
   Additiva, nessun backfill.
2. Deploy backend prima del frontend: un frontend nuovo verso un backend vecchio
   invierebbe `chiaveClient` senza idempotenza.
3. Deploy PWA: rimozione del `dataGroup` api (le cache SW esistenti vengono scartate con
   la nuova versione).
4. Rollback: frontend precedente (la coda locale resta in IndexedDB e verrebbe ripresa da
   una nuova reinstallazione della versione offline); backend precedente ignora
   `chiaveClient`.
