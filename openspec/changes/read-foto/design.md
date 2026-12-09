# Design

## Context

- Il modulo di nuova bolletta è `frontend/src/app/bollette/bolletta-modale.component` e
  salva con `BollettaRichiesta` (utenza, periodo, importo, scadenza, consumo, numero
  documento, data emissione, note) tramite `BolletteService`.
- Le utenze (`Utenza`: tipo, fornitore, unità di misura) sono già caricate nel modale.
- Vincolo utente: soluzione **gratuita** e file **non salvato**, solo letto.
- La PWA ha un service worker (`@angular/service-worker`) e supporta l'uso offline
  (change `add-offline`).
- Esiste già la change `add-allegati-bollette` (salvataggio del documento): complementare
  ma indipendente; qui il file non viene mai conservato.

## Goals / Non-Goals

**Goals:**
- Zero costi ricorrenti, zero API key, zero invii a terzi: tutto nel dispositivo.
- Buona resa sui PDF digitali (il caso più comune: bollette scaricate dall'area clienti o
  ricevute via e-mail) e resa accettabile su foto nitide.
- Precompilazione prudente: meglio un campo vuoto che un valore sbagliato.

**Non-Goals:**
- Salvare il documento (vedi `add-allegati-bollette`).
- Estrazione di righe di dettaglio, ripartizione di consumi o letture contatore.
- Creare la bolletta senza conferma.
- Modifica di bollette esistenti (solo nuova bolletta, in questa change).
- Supporto a layout specifici per fornitore: euristiche generiche, estendibili in seguito.

## Decisions

### D1. Lettura interamente client-side
Nessun endpoint nuovo. Il file è un `File`/`Blob` in memoria, mai scritto su disco né in
cache, mai inviato. Soddisfa "non salvato" e privacy per costruzione, e non carica
Cloud Run. Alternative scartate: Claude API/Document AI (a pagamento o con invio a terzi,
contro il vincolo "gratuito"); OCR sul backend (immagine pesante, CPU su Cloud Run).

### D2. Due motori in cascata
1. **PDF**: `pdfjs-dist` estrae il testo nativo delle prime 4 pagine. Se il testo ottenuto
   ha meno di ~80 caratteri utili, il PDF è considerato scansionato.
2. **Immagini e PDF scansionati**: `tesseract.js` con lingua `ita`; le pagine PDF sono
   rasterizzate su canvas (scala ~2) e poi lette. Le foto sono ridimensionate a max
   ~2000 px sul lato lungo prima dell'OCR (velocità e memoria sui telefoni).

Entrambe le librerie sono importate con `import()` dinamico solo alla prima scansione, così
il bundle iniziale non cresce. Il worker pdf.js e quello Tesseract sono terminati a fine
lettura (o all'annullamento) per liberare memoria.

### D3. Dati lingua e core WASM serviti dall'app
Di default Tesseract.js scarica `ita.traineddata` e il core WASM da CDN. Si configurano
invece `workerPath`, `corePath` e `langPath` verso `assets/ocr/` (copiati dal build),
con `ita.traineddata` "fast" (~2 MB). Così non c'è dipendenza da CDN e, tramite
`ngsw-config.json` (asset group `lazy`, `updateMode: prefetch` disattivato), vengono messi
in cache dal service worker alla prima scansione: dopo quella, la lettura funziona anche
offline. Questa cache è dei soli dati del motore, non dei documenti dell'utente.

### D4. Parser testuale puro
`bollette/lettura/estrai-dati-bolletta.ts`: funzione pura `testo → DatiLetti` (nessun I/O),
quindi testabile con testi di esempio. Strategia a **etichette**:
- normalizza (spazi, `O`/`0` e `l`/`1` solo accanto a cifre, trattini);
- **importo**: cerca per priorità etichette tipo "totale da pagare", "importo da pagare",
  "totale bolletta/fattura", "da pagare"; prende il primo importo valido dopo l'etichetta;
  se nessuna etichetta, nessun valore (non si indovina il "massimo importo"); segno
  negativo con "a credito", "rimborso", "credito a suo favore" o simili;
- **scadenza**: etichette "scadenza", "da pagare entro", "pagamento entro";
- **periodo**: "dal … al …", "periodo di fatturazione/competenza/riferimento",
  "dal gg/mm/aaaa al gg/mm/aaaa";
- **emissione**: "data emissione", "emessa il", "data fattura";
- **numero documento**: "fattura n.", "bolletta n.", "numero documento";
- **consumo**: numero seguito da kWh, Smc/mc, m³, GB nell'ambito del periodo; se più
  valori, quello più vicino a "consumo/consumi fatturati".
- Date: `gg/mm/aaaa`, `gg-mm-aaaa`, `gg.mm.aaaa`, `gg mese aaaa` (mesi italiani, anche
  abbreviati). Importi: `1.234,56`, `1234,56`, `€ 12,5`.
Ogni campo ha `valore` e `affidabilita` (alta se trovato accanto a un'etichetta
prioritaria, media altrimenti); i valori incoerenti (scadenza anteriore all'emissione di
oltre un anno, periodo invertito, importo 0) vengono scartati.

### D5. Utenza suggerita
Si normalizza il testo (minuscole, senza accenti) e si cercano il nome del fornitore e
il tipo di utenza (parole chiave: kWh/energia elettrica → Luce, Smc/gas → Gas, mc/idrico
→ Acqua, ecc.). Si seleziona solo se le utenze candidate sono esattamente una; l'esito
non sovrascrive una scelta già fatta.

### D6. Precompilazione non distruttiva
Il servizio restituisce `DatiLetti`; il modale applica con `patchValue` solo ai campi **non
modificati dall'utente** (`pristine`/vuoti) e segna i campi riempiti in un `Set` "letti
dal documento" per l'evidenziazione (colore + icona + testo accessibile, non solo colore).
Alla modifica manuale il campo esce dal set. Le validazioni del form restano invariate.

### D7. Acquisizione
Due `<input type="file" hidden>`: uno con `accept="application/pdf,image/*"` (Carica) e
uno con `accept="image/*" capture="environment"` (Scansiona), come in `add-allegati-bollette`
per la fotocamera. Niente plugin Capacitor Camera per ora (la PWA basta; il plugin si
valuterà con le build native). Controlli lato client: tipo (PDF/JPEG/PNG/WebP) e
dimensione ≤ 20 MB. Il permesso fotocamera negato si manifesta come nessun file scelto: si
mostra il suggerimento "Carica PDF".

### D8. Stato, annullamento, esito
Servizio `LetturaBollettaService` con segnali `stato` (`inattivo | lettura | ok | vuoto |
errore`), `avanzamento` (0–1) e metodo `annulla()` (`AbortController`: termina i worker).
Il modale mostra una barra di avanzamento, un riepilogo "Letti N campi: controlla prima di
salvare" e un avviso se nulla è stato trovato. Il testo estratto vive solo nella variabile
locale della funzione di lettura e non è mai loggato né salvato.

## Risks / Trade-offs

- **Qualità OCR su foto** → è il motivo della conferma obbligatoria, dell'evidenziazione e
  della scelta di lasciare vuoto ciò che non è certo; consigli a video ("luce uniforme,
  documento piano, tutta la pagina").
- **Peso del motore (~2 MB lingua + WASM ~4 MB)** → lazy, in cache dopo il primo uso,
  messaggio sul primo caricamento.
- **Lentezza su telefoni vecchi (5–20 s a pagina)** → ridimensionamento, limite di 4
  pagine, barra di avanzamento e annullamento.
- **Layout non previsti dal parser** → euristiche a etichetta incrementali; i testi di
  esempio nei test fanno da regressione; fornitori nuovi si aggiungono senza toccare l'UI.
- **Memoria dei canvas su mobile** → una pagina alla volta, canvas rilasciato subito.

## Open Questions

Nessuna bloccante. Da rivalutare dopo l'uso reale: aggiungere il plugin Capacitor Camera
nelle build native e un'eventuale lettura opzionale tramite servizio cloud se la resa
dell'OCR non basta.
