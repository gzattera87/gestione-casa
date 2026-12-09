# Lettura delle bollette da foto o PDF

Nel modulo di **nuova bolletta** i pulsanti **Scansiona con la fotocamera** e **Carica PDF**
leggono il documento e precompilano il modulo. Tutto avviene sul dispositivo: il file e il testo
letto non vengono inviati all'API né a servizi esterni, non sono salvati e vengono scartati a
lettura finita. Nulla è creato finché non si preme **Salva**.

## Come funziona

- **PDF digitale** (scaricato dall'area clienti o ricevuto via e-mail): si legge il testo nativo con
  pdf.js. È il caso più affidabile.
- **Foto o PDF scansionato**: OCR in italiano con Tesseract.js (WebAssembly), fino a 4 pagine.
  Le foto sono ridimensionate a 2000 px sul lato lungo.
- Il parser (`frontend/src/app/bollette/lettura/estrai-dati-bolletta.ts`) cerca per etichette:
  numero documento, emissione, periodo, consumo, importo totale e scadenza. Se non è sicuro lascia
  il campo vuoto. L'utenza è suggerita solo se la corrispondenza (fornitore, codice, tipo) è univoca.
- I campi precompilati sono evidenziati come «letto dal documento» finché non vengono modificati; i
  valori già inseriti a mano non vengono mai sostituiti.

## Dati del motore OCR e uso offline

I file del motore (worker, core WASM, `ita.traineddata.gz`, worker pdf.js) sono copiati in
`assets/ocr/` dal build (`angular.json`) e messi in cache dal service worker alla **prima lettura**
(`ngsw-config.json`, gruppo `ocr`, lazy). Quindi:

- la **prima lettura da foto** richiede la connessione (circa 8 MB); se manca, l'app lo segnala;
- dopo, la lettura funziona anche **offline**;
- i PDF con testo selezionabile non usano l'OCR e si leggono comunque.

## Consigli per una buona foto

Luce uniforme, documento piano, inquadrare tutta la pagina, niente riflessi. Se la resa è scarsa,
meglio il PDF scaricato dall'area clienti.

## Prova manuale su telefono (PWA)

1. Foto di una bolletta cartacea (Android e iPhone).
2. PDF digitale.
3. PDF scansionato.
4. Prima lettura da foto senza rete → messaggio «serve la connessione per la prima lettura».
5. Seconda lettura dopo che i dati OCR sono in cache, anche offline → funziona.

## Resa per fornitore

| Fornitore | Tipo | Documento | Android | iPhone | Campi letti bene | Note |
| --------- | ---- | --------- | ------- | ------ | ---------------- | ---- |
|           |      |           |         |        |                  |      |
