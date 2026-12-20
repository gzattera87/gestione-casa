# Tasks

Nessun task Backend: non cambiano API né database.

## 1. Frontend

- [x] 1.1 Aggiungere `ion-refresher` a `movimenti.page.html` e il metodo `aggiorna` in `movimenti.page.ts` (design, decisione 1); in `movimenti.page.spec.ts` verificare che rilegga movimenti e anagrafiche con mese e filtri correnti, avvii la sincronizzazione e chiami `complete()` anche se una lettura fallisce (`npm run test:unit` verde)
- [x] 1.2 Aggiungere `overscroll-behavior-y: none` su `html` e `body` in `frontend/src/global.scss`; verificare con un test e2e che il valore calcolato su `html` sia `none` e che `npm run build` riesca

## 2. Test

- [x] 2.1 Eseguire `npx playwright test e2e/sblocco-biometrico.spec.ts e2e/offline.spec.ts e2e/navigazione.spec.ts` e verificare che siano verdi
- [x] 2.2 Sul telefono, con lo sblocco attivo e l'ambiente DEV: trascinare giù Movimenti (dati aggiornati, niente impronta), Bollette (nessuna ricarica), e controllare che lo scorrimento dell'elenco e lo swipe del mese funzionino come prima
