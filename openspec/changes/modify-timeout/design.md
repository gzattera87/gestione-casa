# Design

## Context

Il servizio `SbloccoBiometricoService`
(`frontend/src/app/core/sblocco-biometrico.service.ts`) funziona così:

- tiene in memoria `nascostoIl`, valorizzato all'evento `visibilitychange`
  `hidden`;
- al ritorno `visible`, se sono passati più di `SOGLIA_BACKGROUND_MS = 60_000`,
  chiama `blocca()`;
- `inizializza()` blocca sempre l'app se lo sblocco è `attivo()`.

La configurazione `ConfigSblocco { uid, credentialId, attivatoIl }` è salvata
in `Preferences` alla chiave `sbloccoBiometrico`.

Quando il sistema scarica la PWA dalla memoria, la memoria si perde e
`inizializza()` blocca di nuovo l'app. È la causa principale delle richieste
continue (vedi proposal.md, Why).

## Goals / Non-Goals

**Goals:**
- Tempo di blocco scelto dall'utente, con 5 minuti come predefinito.
- Una ricarica della pagina entro il tempo di blocco non chiede l'impronta.
- Nessuna regressione: nessuna chiamata a `/api/v1` prima dello sblocco, se
  lo sblocco è richiesto.

**Non-Goals:**
- Distinguere tra "chiusura dal multitasking" e "scaricata dal sistema". Il
  web non lo permette: entro il tempo di blocco valgono le stesse regole.
- Sincronizzare la preferenza tra dispositivi o salvarla sul backend.
- Nessun cambio a DB, entità, migration o endpoint. Questa change non tocca
  tabelle né API.

## Decisions

### 1. Tempo di blocco dentro `ConfigSblocco`
Si aggiunge `timeoutMinuti?: 0 | 1 | 5 | 15 | 30` a `ConfigSblocco`. Se il
campo manca, vale 5. Così le configurazioni esistenti passano a 5 minuti senza
migrazione.
- *Perché qui:* la preferenza ha lo stesso ambito dello sblocco (dispositivo +
  utente). Viene già cancellata da logout, `disattiva()` ed `esci()`.
- *Alternativa scartata:* una chiave separata in `Preferences`. Andrebbe pulita
  a parte e potrebbe sopravvivere a un cambio di utente.
- Nuovo metodo `impostaTimeout(minuti)`: aggiorna il signal `config` e lo salva
  in `Preferences`. Un signal calcolato `timeoutMinuti` lo espone alle
  Impostazioni.

### 2. Istante di uscita persistito in `localStorage`
All'evento `hidden` si scrive `sbloccoNascostoIl` (epoch ms) in `localStorage`.
È sincrono, mentre `Preferences` è asincrono e la pagina può essere scaricata
subito dopo l'evento. Si scrive solo se la chiave non c'è già, come fa oggi
`??=`. La chiave viene rimossa:
- al ritorno `visible`, dopo la valutazione;
- in `rilascia()`, cioè a sblocco, logout e disattivazione;
- in `cancellaConfigSblocco()`.

Emerso in implementazione:
- si scrive solo con sblocco attivo e app **sbloccata**: altrimenti mandare in
  background l'app bloccata e ricaricarla salterebbe la verifica;
- ricaricando una pagina visibile il browser emette `hidden` dopo `pagehide`:
  quell'evento si ignora (`pagehide` con `persisted = false`);
- al ritorno `visible` si usa il valore in memoria, che è della singola scheda:
  la chiave persistita serve solo dopo una ricarica.

- *Alternativa scartata:* `sessionStorage`. Su alcuni browser mobili non
  sopravvive allo scaricamento della PWA, che è proprio il caso da risolvere.

### 3. Decisione all'avvio
In `inizializza()`, se `attivo()`:
- si legge `sbloccoNascostoIl`;
- se esiste e vale `0 <= adesso - nascostoIl <= timeout`, l'app parte
  sbloccata;
- altrimenti parte bloccata, come oggi;
- in entrambi i casi la chiave si rimuove.

Un orologio spostato indietro (differenza negativa) blocca l'app. Con "Subito"
(timeout 0) l'app parte sempre bloccata, salvo una differenza esattamente
uguale a 0.
- `authGuard` usa già `attendiSblocco()`, quindi non cambia: se l'app non è
  bloccata, l'attesa si risolve subito.

### 4. Confronto al ritorno
Al ritorno l'app si blocca se `adesso - nascostoIl > timeoutMs`. La regola
resta stretta come oggi, e con 0 qualsiasi assenza blocca l'app.

### 5. Verifica in corso esclusa dal conteggio
Un flag `verificaInCorso` vale true durante `sblocca()` e `attiva()`, intorno
alle chiamate WebAuthn. Mentre è attivo, `cambioVisibilita()` ignora gli
eventi: non scrive l'istante di uscita e non blocca l'app. Così il prompt di
sistema, che su alcuni dispositivi genera `hidden`/`visible`, non fa ribloccare
l'app con "Subito".

### 6. UI nelle Impostazioni
Sotto il toggle, visibile solo con `sbloccoAttivo()`, si aggiunge un `ion-item`
con un `ion-select` "Blocca dopo" (interfaccia `popover`). Le opzioni sono
Subito / 1 minuto / 5 minuti / 15 minuti / 30 minuti. Al cambio si chiama
`impostaTimeout`.

Il sottotitolo del toggle diventa "Chiede la biometria all'apertura e dopo
un'assenza". Cambiare il tempo di blocco non chiede la biometria: chi ha l'app
sbloccata in mano vede già tutti i dati.

## Risks / Trade-offs

- [Chiusura volontaria e riapertura entro il tempo di blocco: nessuna
  impronta] → È il compromesso scelto dall'utente. Il tempo è configurabile e
  "Subito" ripristina il comportamento più restrittivo. Va scritto in
  `docs/sblocco-biometrico.md`.
- [Il valore in `localStorage` si può manipolare dagli strumenti di sviluppo]
  → Il limite esiste già e è già documentato: lo sblocco non è una protezione
  crittografica.
- [Più schede aperte condividono `localStorage`] → Lo scenario è marginale su
  smartphone. Al peggio una scheda consuma l'uscita di un'altra e l'app chiede
  l'impronta in più (resta sul lato sicuro).
- [Aumento del predefinito da 60 s a 5 min per chi ha già lo sblocco attivo] →
  È la richiesta esplicita dell'utente. Si può modificare dalle Impostazioni.

## Migration Plan

Non serve una migrazione dati: `timeoutMinuti` assente vale 5. Per tornare
indietro basta il revert del frontend. La chiave `sbloccoNascostoIl` rimasta in
`localStorage` viene ignorata dalla versione precedente.
