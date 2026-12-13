# Tasks

## 1. Frontend – Menu "La mia area"

- [x] 1.1 Creare `tabs/mia-area-menu.component` (ts/html/scss) standalone con input `aperto` e output `chiudi`: sfondo fisso fino al bordo superiore della barra, colonna di tre `button` con etichetta e tondo in stile FAB (Impostazioni, Dashboard, Bollette dall'alto), `role="menu"`/`menuitem`, animazione CSS scalata disattivata con `prefers-reduced-motion`; la scelta naviga a `/tabs/<sezione>` ed emette `chiudi`. Verifica: spec del componente su ordine ed etichette delle voci, navigazione alla voce scelta, `chiudi` al tocco sullo sfondo e con `Escape`, nulla di visibile con `aperto = false`
- [x] 1.2 Gestire il focus: all'apertura sulla prima voce, alla chiusura senza scelta di nuovo sul pulsante "La mia area". Verifica: spec del componente su `document.activeElement` dopo apertura e chiusura

## 2. Frontend – Barra in basso

- [x] 2.1 Aggiornare `tabs.page.html`/`.ts`: tenere gli `ion-tab-button` Movimenti, Spesa, Dare/Avere; aggiungere il `button` "La mia area" (icona `person-circle`, `close` a menu aperto, `aria-haspopup`, `aria-expanded`, `aria-controls`) che alterna `menuAperto`; rendere `app-mia-area-menu`; registrare le icone nuove. Verifica: `tabs.page.spec.ts` aggiornato con le etichette `['Movimenti', 'Spesa', 'Dare/Avere', 'La mia area']` e il menu che si apre e si richiude al secondo tocco
- [x] 2.2 Chiudere il menu su `NavigationEnd` e con il tasto Indietro (`Platform.backButton.subscribeWithPriority(101, …)` e, nella PWA, `CloseWatcher`; registrati solo a menu aperto e rimossi alla chiusura). Verifica: spec di `TabsPage` che emette un `NavigationEnd` finto e invoca il gestore Indietro, controllando `menuAperto() === false` e la rimozione della sottoscrizione
- [x] 2.3 Evidenziare "La mia area" (`tab-selected`, `aria-current="page"`) con `inMiaArea` calcolato dall'URL per `/tabs/bollette…`, `/tabs/dashboard…`, `/tabs/impostazioni…`. Verifica: spec di `TabsPage` sugli URL `/tabs/impostazioni/categorie`, `/tabs/bollette?abitazione=7` (evidenziata) e `/tabs/spesa/3` (non evidenziata)
- [x] 2.4 Riscrivere `tabs.page.scss`: togliere le compressioni per sei schede e stilizzare il `button` con le variabili di `ion-tab-bar` (colore normale/selezionato, icona sopra, etichetta sotto). Verifica: `ng serve`, controllo a 360 px in modalità `md` e `ios` che le quattro voci siano uniformi e le etichette intere

## 3. Test end-to-end

- [x] 3.1 Aggiornare `e2e/spesa.spec.ts` (etichette della barra) ed `e2e/importo-nascosto.spec.ts` (passaggio a Bollette tramite "La mia area" → "Bollette"). Verifica: `npm run test:e2e` su questi due file passa
- [x] 3.2 Aggiungere `e2e/navigazione.spec.ts`: apertura del menu da Movimenti, scelta di Dashboard con "La mia area" evidenziata, tocco sullo sfondo nel punto del FAB "+" che chiude il menu senza aprire il modale del movimento, apertura diretta di `/tabs/bollette` con voce evidenziata. Verifica: `npm run test:e2e -- navigazione` passa

## 4. Verifica d'insieme

- [x] 4.1 Eseguire `npm run lint`, `npm run test:unit` e `npm run test:e2e` nel frontend, poi `openspec validate modify-layout --strict`; verificare che passino tutti
- [ ] 4.2 Prova manuale su telefono (PWA installata): navigare tra le quattro voci, aprire Bollette/Dashboard/Impostazioni dal menu, chiuderlo con Indietro e con tocco sullo sfondo, aprire un promemoria di scadenza e controllare che "La mia area" sia evidenziata

## Workflow follow-up

- Archiviare il change dopo la revisione, sincronizzando la nuova spec `navigazione`.
