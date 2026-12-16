# Design

## Context

I 25 campi interessati sono tutti `ion-select` con `ion-select-option` figli, ma collegati in due modi: `formControlName` nei moduli, `[value]` + `(ionChange)` nel filtro bollette e nella dashboard. Sedici hanno anche la direttiva `appLookupNuovo`, che riconosce il valore sentinella `NUOVO` (-1) in `valueChanges`, ripristina il valore precedente e apre la modale di creazione. Alcuni moduli usano `(ionChange)` per sapere che l'utente ha scelto a mano (`modalitaScelta()`, `fornitoreScelto()`).

Nessuna interfaccia di `ion-select` in Ionic 9 (`alert`, `action-sheet`, `popover`, `modal`) ha una ricerca. Le voci sono già tutte nel client, anche offline tramite la cache.

## Goals / Non-Goals

**Goals:**
- Un solo componente di scelta con ricerca, senza toccare la logica dei moduli né `LookupNuovoDirective`.

**Non-Goals:**
- Ricerca lato server o ricerca approssimata.
- Precompilare il nome della nuova voce con il testo cercato.
- Cambiare la ricerca già presente nelle pagine Fornitori, Categorie utenze e Movimenti.
- Ricerca a scelta multipla: l'unico campo multiplo (Intestatari) sceglie persone.

## Decisions

1. **Direttiva `appLookupRicerca` su `ion-select`** (`shared/lookup-ricerca/`), che sostituisce solo l'apertura dell'elenco. `ion-select` continua a mostrare etichetta, valore, segnaposto e stato disabilitato.
   *Alternativa scartata:* un componente `app-lookup` al posto di `ion-select`. Più pulito in teoria, ma richiede di riscrivere 25 campi, un `ControlValueAccessor` e gli spec che cercano `ion-select`.

2. **Intercettare il click in fase di cattura** sull'host (`addEventListener('click', …, { capture: true })`) con `stopImmediatePropagation()`, così l'apertura nativa non parte. Copre anche Invio e Spazio, che sul pulsante interno generano un click, e il tocco sul bordo di `ion-item`, che lo inoltra al campo. Se il campo è disabilitato la direttiva non fa nulla. Un indicatore interno evita la doppia apertura.

3. **Voci lette dagli `ion-select-option` figli** all'apertura (valore, testo, disabilitato). I template restano l'unica fonte: filtri su attive/disattivate, suffissi come "(disattivata)" e voci create in linea funzionano senza altro codice.

4. **`SceltaModaleComponent`** aperta con `ModalController`: intestazione con «Annulla» e l'etichetta del campo, `ion-searchbar`, elenco di `ion-radio` con la voce corrente selezionata. Il titolo viene da `label` o `aria-label`. Il tocco sulla voce chiude con ruolo `scelta`, anche se è quella già selezionata. È una modale intera come le altre e non un foglio a mezza altezza, perché la tastiera a schermo coprirebbe i risultati.

5. **Applicare la scelta come fa `ion-select`**: dopo `onDidDismiss`, se il valore è cambiato, si imposta `value` sull'elemento e si emette un evento DOM `ionChange` con `detail.value`. Il value accessor di Ionic e gli `(ionChange)` dei template ascoltano proprio quell'evento, quindi entrambi i tipi di collegamento funzionano. Aspettare la chiusura serve a «+ Nuovo…»: la modale di creazione si apre sopra il modulo e non sopra l'elenco.
   *Alternativa scartata:* `NgControl.setValue`. Non copre i due campi senza form control e non farebbe scattare `modalitaScelta()` e `fornitoreScelto()`.

6. **«+ Nuovo…» riconosciuto dal valore `NUOVO`**: esclusa dal filtro e sempre in fondo. Tutte le altre, comprese «Nessuno» e «Tutte», sono voci normali e seguono la ricerca. Il messaggio di nessun risultato dipende dalle sole voci normali.

7. **Confronto del testo in `shared/testo.ts`**: `trim`, `normalize('NFD')` senza segni diacritici, minuscolo, poi `includes`. Si filtra a ogni tasto, senza attesa: gli elenchi sono di decine di voci.

8. **Fuoco iniziale** sulla casella di ricerca solo con puntatore preciso (`matchMedia('(pointer: fine)')`).

9. **Attributo `interface` rimosso** dai 25 campi, dove non avrebbe più effetto.

**Database ed endpoint:** nessuna tabella, colonna, vincolo o indice toccati; nessun endpoint nuovo o modificato. L'isolamento tra abitazioni resta quello degli elenchi già caricati da `/api/v1/abitazioni/{abitazioneId}/…`, su cui la ricerca lavora.

## Risks / Trade-offs

- [Un aggiornamento di Ionic cambia il modo in cui `ion-select` si apre o notifica la scelta] → la dipendenza sta in una sola direttiva, con spec sui due tipi di collegamento ed e2e su un browser reale.
- [Un componente usa l'attributo ma dimentica di importare la direttiva: Angular non segnala nulla e si apre il vecchio elenco] → ogni campo ha un test che verifica la presenza della direttiva.
- [Con pochissime voci la modale intera è più pesante del menu a comparsa] → accettato: comportamento uguale ovunque, e la scelta resta di due tocchi.
- [Le voci sono lette all'apertura: se l'elenco si aggiorna mentre è aperto non cambia] → basta riaprire; gli elenchi sono caricati prima dell'apertura dei moduli.
- [Conflitti con `add-import-csv` e `add-allegati-bollette`, ancora da implementare] → nessuna sovrapposizione di requisiti; eventuali nuovi campi di anagrafica useranno la stessa direttiva.
