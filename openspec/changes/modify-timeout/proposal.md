# Proposal

## Why

Con lo sblocco biometrico attivo l'app chiede l'impronta anche dopo un'assenza
di pochi secondi, senza che sia stata chiusa. La soglia attuale è fissa a 60
secondi, ma il problema principale è un altro. Quando la PWA va in background,
Android e iOS possono scaricarla dalla memoria. Al ritorno la pagina si
ricarica e l'app tratta il ritorno come una nuova apertura, che blocca sempre.
Il momento in cui l'app è andata in background vive solo in memoria e si perde
con il ricaricamento. Il risultato è un'impronta richiesta di continuo, che
rende lo sblocco fastidioso da usare.

## What Changes

- Il **tempo di blocco** diventa configurabile nelle Impostazioni, sotto
  l'interruttore "Sblocco con impronta / Face ID", con questi valori: Subito,
  1 minuto, 5 minuti, 15 minuti, 30 minuti. Il valore predefinito è
  **5 minuti**, anche per chi ha già attivato lo sblocco (oggi sono 60
  secondi).
- Il momento in cui l'app va in background viene salvato sul dispositivo e non
  più solo in memoria. Se il sistema ricarica l'app entro il tempo di blocco,
  la riapertura conta come un ritorno dal background e non chiede l'impronta.
- Un vero avvio richiede sempre l'impronta, come oggi. Un vero avvio è
  un'apertura senza un'uscita recente registrata, oppure con un'uscita più
  vecchia del tempo di blocco.
- La verifica biometrica in corso non conta come "uscita dall'app", così il
  prompt di sistema non fa ribloccare subito l'app con l'opzione "Subito".

## Capabilities

### New Capabilities

Nessuna.

### Modified Capabilities

- `sblocco-biometrico`: cambiano tre cose.
  - Il ritorno dal background usa il tempo di blocco scelto dall'utente al
    posto dei 60 secondi fissi.
  - Una ricarica della pagina entro quel tempo non conta come avvio.
  - Si aggiunge il requisito sulla scelta del tempo di blocco nelle
    Impostazioni.

## Impact

- **Frontend**:
  - `frontend/src/app/core/sblocco-biometrico.service.ts`: soglia letta dalla
    configurazione, istante di uscita persistito, verifica all'avvio.
  - `frontend/src/app/core/sblocco-config.ts`: pulizia anche dell'istante di
    uscita.
  - Impostazioni: `impostazioni.page.html` / `.ts`, con un nuovo `ion-select`
    visibile solo a sblocco attivo.
- **Test**: unit test del servizio e delle Impostazioni, aggiornamento dei
  test sui 59/61 secondi.
- **Documentazione**: `docs/sblocco-biometrico.md`.
- **Backend / DB / API**: nessun impatto. La preferenza è locale al
  dispositivo.
