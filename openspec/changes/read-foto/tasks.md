# Tasks

## 1. Dipendenze e asset OCR

- [x] 1.1 Aggiungere `pdfjs-dist` e `tesseract.js` al frontend; copiare worker pdf.js, core WASM Tesseract e `ita.traineddata` (fast) in `assets/ocr/` tramite `angular.json`. Verifica: `ng build` verde e i file compaiono in `dist`; bundle iniziale invariato (le librerie sono in chunk lazy).
- [x] 1.2 Aggiungere in `ngsw-config.json` un asset group lazy per `assets/ocr/**`. Verifica: in build di produzione i file sono elencati in `ngsw.json`.

## 2. Parser testuale

- [x] 2.1 `bollette/lettura/estrai-dati-bolletta.ts`: normalizzazione, parsing di date italiane (numeriche e con mese in lettere) e importi (`1.234,56`, `€ 12,5`) (D4). Verifica: spec Vitest sui formati.
- [x] 2.2 Estrazione di importo totale (priorità etichette, segno a credito), scadenza, periodo, emissione, numero documento, consumo; scarto dei valori incoerenti. Verifica: spec con almeno 4 testi di esempio anonimi (luce, gas, acqua, internet) e il caso "più importi" e "conguaglio a credito".
- [x] 2.3 Suggerimento utenza (D5) con selezione solo se univoca. Verifica: spec su corrispondenza univoca, ambigua e assente.

## 3. Servizio di lettura

- [x] 3.1 `LetturaBollettaService`: validazione file (tipo, 20 MB), lettura testo PDF con pdf.js (max 4 pagine), riconoscimento di PDF senza testo (D2). Verifica: spec con pdf.js simulato.
- [x] 3.2 OCR con Tesseract.js `ita` per immagini (ridimensionate a ~2000 px) e pagine PDF rasterizzate; percorsi `assets/ocr/`; terminazione dei worker (D3). Verifica: spec con Tesseract simulato: avanzamento, risultato, worker terminato a fine lettura e su errore.
- [x] 3.3 Stato, avanzamento e annullamento con `AbortController`; nessun log né persistenza del testo o del file (D8). Verifica: spec "annulla interrompe e scarta"; controllo che nessun `HttpClient`/storage sia invocato durante la lettura.
- [x] 3.4 Errori: PDF protetto/danneggiato, motore OCR non caricabile (messaggio "serve connessione per la prima lettura da foto"), nessun dato trovato. Verifica: spec per ciascun caso.

## 4. Interfaccia

- [x] 4.1 Nel modale di nuova bolletta: pulsanti "Scansiona con la fotocamera" e "Carica PDF" con i due `input file` (D7), barra di avanzamento, pulsante Annulla, consigli di scatto. Verifica: spec del componente.
- [x] 4.2 Precompilazione non distruttiva (D6): `patchValue` solo sui campi vuoti/pristine, utenza suggerita solo se non scelta, evidenziazione "letto dal documento" (colore + icona + testo per lettori di schermo) che sparisce alla modifica, riepilogo "Letti N campi". Verifica: spec su valori già inseriti non sovrascritti e su correzione manuale.
- [x] 4.3 Messaggi per file non supportato, troppo grande, nessun dato letto, lettura fallita e permesso fotocamera/nessun file (suggerimento "Carica PDF"). Verifica: spec dei messaggi.
- [x] 4.4 Le azioni di lettura sono nascoste in modifica di una bolletta esistente. Verifica: spec del modale.

## 5. Verifica integrata

- [x] 5.1 Test che la richiesta di salvataggio contiene solo i campi del modulo e che durante la lettura non parte alcuna richiesta HTTP verso l'API. Verifica: spec del modale con `HttpTestingController`.
- [x] 5.2 `e2e/lettura-bolletta.spec.ts` (backend simulato): carica un PDF digitale di prova, vede il modulo precompilato ed evidenziato, corregge l'importo e salva. Verifica: `npm run test:e2e` verde.
- [x] 5.3 `npm run lint` e `npm run test:unit` verdi.
- [ ] 5.4 Prova manuale su Android e iPhone (PWA): foto di una bolletta cartacea, PDF digitale, PDF scansionato, prima lettura senza rete (messaggio) e seconda dopo il caching dei dati OCR (funziona offline). Annotare la resa per fornitore in `docs/lettura-bollette.md`.
- [x] 5.5 `openspec validate read-foto --strict` senza errori.
