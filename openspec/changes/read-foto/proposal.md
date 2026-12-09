# Proposal

## Why

Registrare una bolletta oggi significa ricopiare a mano numero documento, periodo,
consumo, importo e scadenza dal documento. È lento e soggetto a errori di battitura.
Fotografare la bolletta con il telefono o caricarne il PDF e farsi precompilare il modulo
riduce il lavoro a un controllo veloce.

## What Changes

- Nel modulo di **nuova bolletta** compaiono due azioni: **"Scansiona con la fotocamera"**
  e **"Carica PDF"** (selettore file; accetta anche immagini).
- Il documento viene **letto sul dispositivo** e non lascia mai il dispositivo: nessun
  upload verso l'API o servizi di terzi, nessun salvataggio (né su server né in locale).
  Terminata la lettura il file viene scartato.
- Lettura **gratuita e senza API key**: testo nativo dei PDF digitali con pdf.js; per foto
  e PDF scansionati, OCR in italiano con Tesseract.js (WebAssembly) nel browser.
- Dal testo si estraggono, dove riconoscibili: **numero documento, data di emissione,
  periodo di competenza, consumo, importo totale, data di scadenza** e un'**utenza
  suggerita** (confronto con tipo/fornitore/codice delle utenze attive).
- I valori estratti **precompilano il modulo**; l'utente li controlla, li corregge e salva
  come una bolletta normale. Nulla viene creato senza conferma. I campi non riconosciuti
  restano vuoti; i campi precompilati sono evidenziati come "letti dal documento".
- Se la lettura non trova nulla di utile, l'utente è avvisato e compila a mano.

## Capabilities

### New Capabilities
- `lettura-bollette`: acquisizione di una bolletta da fotocamera o PDF, lettura locale del
  contenuto ed estrazione dei dati per precompilare il modulo, senza conservare il file.

### Modified Capabilities
<!-- Nessuna: il salvataggio resta quello di `bollette`; la lettura è solo un aiuto alla compilazione. -->

## Impact

- **Backend**: nessuna modifica (il file non passa dall'API).
- **Frontend**: nuove dipendenze `pdfjs-dist` e `tesseract.js`, caricate in modo lazy solo
  alla prima scansione (bundle iniziale invariato); dati lingua `ita` serviti dagli asset
  dell'app e messi in cache dal service worker (primo uso con rete, poi anche offline);
  servizio di lettura, parser testuale puro, pulsanti e stato di avanzamento nel modale
  bolletta.
- **Privacy**: i dati della bolletta restano sul dispositivo fino al salvataggio.
- **Limiti noti**: l'OCR è meno affidabile di un servizio cloud su foto sfocate o layout
  insoliti; per questo la conferma dell'utente è obbligatoria.
- **Test**: Vitest sul parser con testi di bollette di esempio (anonimi), sul servizio con
  motori simulati e sul modale; Playwright con un PDF di prova.
