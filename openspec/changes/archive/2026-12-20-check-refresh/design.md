## Context

- `movimenti.page.html` non ha `ion-refresher`; dashboard e liste della spesa sì (`aggiorna(evento)` che attende il caricamento e chiama `complete()`).
- `global.scss` e il CSS di Ionic non impostano `overscroll-behavior` sulla radice: il trascinamento oltre l'inizio può arrivare al browser, che ricarica la pagina.
- `SbloccoBiometricoService` non registra un'uscita se la pagina è ricaricata da visibile, quindi all'avvio chiede la biometria (spec `sblocco-biometrico`, voluto).
- La causa è dedotta dal codice e dalla segnalazione; non è stata riprodotta su un dispositivo.

## Goals / Non-Goals

**Goals:** il trascinamento non provoca mai una ricarica; su Movimenti aggiorna i dati.

**Non-Goals:**
- Cambiare le regole dello sblocco biometrico o l'accesso Google.
- Aggiungere l'aggiornamento a trascinamento ad altre pagine.
- Evitare la biometria dopo una ricarica esplicita (menu del browser, F5).

## Decisions

**1. `ion-refresher` su Movimenti**, come nelle altre pagine. `aggiorna` attende `ricarica()` e `caricaAnagrafiche()` e chiama `complete()` in un `finally`; avvia `SincronizzazioneService.sincronizza()` senza attenderla, perché l'elenco si ricarica già da sé quando la coda viene inviata. Non rilancia la generazione delle ricorrenze.

**2. `overscroll-behavior-y: none` su `html` e `body` in `global.scss`.** Spegne il gesto nativo per tutte le pagine, anche quelle senza refresher. Il valore su `html` è quello che conta per la finestra del browser.
- Alternativa: un refresher su ogni pagina. Più codice, e le pagine dimenticate continuerebbero a ricaricare.

**3. Sblocco biometrico invariato.** Alternativa: considerare una ricarica a pagina visibile come un ritorno dal background. Scartata: indebolisce il blocco e la ricarica dal gesto resterebbe comunque (schermata bianca, riavvio completo).

## Risks / Trade-offs

- [Chi usava il gesto per ricaricare l'app, ad esempio per prendere una nuova versione, non può più farlo] → chiudere e riaprire l'app.
- [Il comportamento del gesto varia tra browser e non è simulabile nei test automatici] → verifica manuale sul telefono dopo il deploy in DEV.
- [Errore del server durante l'aggiornamento] → resta il comportamento attuale di `caricaMovimenti` (messaggio d'errore ed elenco vuoto).
