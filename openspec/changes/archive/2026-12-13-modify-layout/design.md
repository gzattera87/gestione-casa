# Design

## Context

La navigazione è in `frontend/src/app/tabs/`: `TabsPage` contiene un `ion-tabs` con sei
`ion-tab-button` (`tab` + `href`) e `tabs.page.scss` comprime i pulsanti per farli stare in
360 px. Le rotte figlie (`tabs.routes.ts`) sono piatte sotto `/tabs`: `bollette`,
`dashboard`, `dashboard/conti`, `impostazioni` e le sue sottopagine `impostazioni/...`.

Vincoli osservati:
- In Ionic Angular un `ion-tab-button` al tocco fa navigare `ion-tabs` alla rotta del suo
  `tab`: non può fare da semplice interruttore di un menu.
- `ion-tabs` seleziona il pulsante il cui `tab` coincide con il primo segmento della rotta;
  per `/tabs/bollette` non ci sarà più un pulsante corrispondente, quindi nessuna voce
  risulterebbe selezionata.
- Le pagine Movimenti, Bollette, Spesa, Dare/Avere e le anagrafiche hanno un `ion-fab` "+"
  in basso a destra, proprio sopra il punto in cui si aprirà il ventaglio.
- `TabsPage.carica()` e `movimenti.page.ts` navigano già a `/tabs/impostazioni/abitazioni` e
  `/tabs/bollette`; la guard delle notifiche usa `/tabs/bollette?abitazione=ID`. Tutte
  restano valide perché le rotte non cambiano.
- Test esistenti legati alla barra: `tabs.page.spec.ts` (ordine delle etichette),
  `e2e/spesa.spec.ts` (ordine delle etichette), `e2e/importo-nascosto.spec.ts` (clic su
  `ion-tab-button[tab="bollette"]`).

## Goals / Non-Goals

**Goals:**
- Barra con quattro voci comode da toccare a 360 px, senza i ritocchi di dimensione attuali.
- Menu "La mia area" leggero, senza nuove dipendenze, accessibile da tastiera e lettore di schermo.

**Non-Goals:**
- Nessun cambio di rotte, pagine, contenuti delle sezioni o del menu Impostazioni.
- Nessuna barra laterale o layout diverso per tablet/desktop.
- Nessuna personalizzazione delle voci da parte dell'utente.

## Decisions

### Nome e icone
Etichetta **"La mia area"** (l'app è tutta in italiano; "My Area" era indicativo), icona
`person-circle` che diventa `close` a menu aperto. Voci del menu: Bollette (`receipt`),
Dashboard (`pie-chart`), Impostazioni (`settings`), le stesse icone di oggi.

### "La mia area" è un `<button>` nella `ion-tab-bar`, non un `ion-tab-button`
Un `button` nativo dentro `ion-tab-bar`, stilizzato come le altre voci (icona sopra,
etichetta sotto, stessi colori e stato selezionato), con `aria-haspopup="menu"`,
`aria-expanded` e `aria-controls`.
- *Alternativa scartata*: `ion-tab-button tab="my-area"` con rotta fittizia: `ion-tabs`
  navigherebbe comunque, e bisognerebbe intercettare e annullare la navigazione.
- *Alternativa scartata*: pagina "hub" `/tabs/my-area` con tre righe: un tocco e una
  pagina in più, e non è il FAB a ventaglio richiesto.

### Menu a ventaglio come componente standalone `MiaAreaMenuComponent`
Nuovo `tabs/mia-area-menu.component.ts` (+ html/scss/spec) reso da `TabsPage` accanto a
`ion-tabs`, con input `aperto` e output `chiudi`. Contiene:
- uno **sfondo** `position: fixed` che copre la pagina fino al bordo superiore della barra
  (la barra resta toccabile, così il secondo tocco su "La mia area" chiude il menu); il tocco
  sullo sfondo emette `chiudi` e, essendo sopra il contenuto, blocca il FAB "+" sottostante;
- una colonna di tre `<button role="menuitem">` (etichetta a pillola a sinistra, tondo in stile
  FAB piccolo con icona), ancorata in basso a destra sopra la voce "La mia area". Parte 78 px
  sopra la barra, oltre il FAB "+" delle pagine: toccando dov'era il "+" si tocca lo sfondo.
  `ion-fab-button` è escluso perché il suo pulsante vero è nello shadow DOM, senza delega del
  focus né di `role`;
- animazione di apertura con CSS (`transform`/`opacity`, ritardo scalato di ~30 ms per
  voce), disattivata con `prefers-reduced-motion`.

La scelta di una voce naviga con `Router.navigateByUrl('/tabs/<sezione>')` ed emette `chiudi`.
- *Alternativa scartata*: `ion-fab` + `ion-fab-list side="top"`: niente etichette di testo
  (tre icone sole sono ambigue), posizionamento nella barra fragile, nessuno sfondo.
- *Alternativa scartata*: `ion-action-sheet`/`ion-popover`: funzionano ma sono un foglio
  dal basso o un popup, non il ventaglio richiesto.

### Stato del menu e chiusure in `TabsPage`
`menuAperto = signal(false)`. Chiusura:
- secondo tocco sulla voce, tocco sullo sfondo, scelta di una voce → `menuAperto.set(false)`;
- `NavigationEnd` del `Router` → chiude (copre notifiche, link interni, altre schede);
- tasto Indietro Android: `Platform.backButton.subscribeWithPriority(101, ...)` registrato
  solo a menu aperto (priorità sopra gli overlay Ionic, 100, e la navigazione, 0) e
  rimosso alla chiusura; `Escape` da tastiera fa lo stesso.
- Nella PWA Ionic non emette `backButton` (`hardwareBackButton` è attivo solo nelle app
  native): a menu aperto si crea anche un `CloseWatcher`, dove il browser lo offre, che
  riceve il tasto Indietro di Android. Senza `CloseWatcher` Indietro cambia pagina e il menu
  si chiude per `NavigationEnd`.
  - *Alternativa scartata*: `experimentalCloseWatcher` di Ionic: cambia il tasto Indietro in
    tutta l'app (modali, navigazione).
All'apertura il focus va alla prima voce; alla chiusura senza scelta torna a "La mia area".

### Voce attiva
`TabsPage` espone `inMiaArea = computed(...)` da un signal dell'URL corrente
(`toSignal` su `Router.events` filtrati per `NavigationEnd`, valore iniziale `router.url`):
vero se il primo segmento dopo `/tabs/` è `bollette`, `dashboard` o `impostazioni`. Il
pulsante riceve la classe `tab-selected` e `aria-current="page"`. Per le altre voci basta
il comportamento di `ion-tabs` (es. `/tabs/spesa/3` → "Spesa"), che su queste rotte non
seleziona nulla: nessun doppio evidenziato.

### Stile della barra
Con quattro voci si tolgono le compressioni di `tabs.page.scss` (larghezza flessibile,
padding 2 px, font 11 px): si torna ai valori di default Ionic, e il `button` riprende le
variabili di `ion-tab-bar` (`--color`, `--color-selected`) per sembrare una voce uguale
alle altre.

## Risks / Trade-offs

- [Bollette, Dashboard e Impostazioni richiedono due tocchi] → Sono le sezioni meno
  frequenti; le notifiche dei promemoria aprono comunque Bollette direttamente.
- [Il `button` personalizzato può discostarsi graficamente dagli `ion-tab-button` tra
  modalità `md` e `ios`] → Usare le stesse variabili CSS della barra e verificare a mano
  in entrambe le modalità.
- [Il ventaglio copre il FAB "+" della pagina] → Voluto: lo sfondo intercetta i tocchi;
  scenario dedicato nella spec e nel test e2e.
- [Test e2e che cliccano la vecchia scheda Bollette] → Aggiornati nello stesso change.

## Migration Plan

Solo frontend: si rilascia con il normale deploy su Firebase Hosting. Rollback con il
deploy della versione precedente. Nessun dato o rotta da migrare.
