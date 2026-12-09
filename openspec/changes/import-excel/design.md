# Design

## Context

- `Movimento` ha importo sempre positivo, il segno lo dà il `Tipo`; la descrizione è max 200
  caratteri. Le regole di forma sono in `DatiMovimentoValidator` / `MovimentoRichiestaValidator`
  (`Casa.Api/Movimenti/DatiMovimento.cs`) e il modulo si registra con `IModuloAbitazione`.
- Categorie, modalità e fornitori hanno `Attiva` e appartengono all'abitazione; i nomi sono
  univoci per abitazione.
- L'API è protetta da JWT Bearer: un link `<a href>` non può scaricare il modello, serve
  una chiamata `HttpClient` con il token e salvataggio del blob.
- Motivazioni in proposal.md; requisiti in specs/import-excel/spec.md.

## Goals / Non-Goals

**Goals:**
- Stessi controlli del modulo movimento, senza duplicarli.
- Nessuno stato lato server tra anteprima e conferma.

**Non-Goals:**
- Giroconti, ripartizione, pagamento bollette, creazione di anagrafiche dal file.
- Formati diversi da `.xlsx` (CSV bancari: vedi `add-import-csv`).
- Idempotenza tra importazioni diverse dello stesso file (si segnalano i possibili duplicati).

## Decisions

### D1. ClosedXML per leggere e scrivere `.xlsx`
Libreria MIT con API semplice per intestazioni, convalida dati (menu a tendina) e lettura
tipizzata delle celle. Alternative: EPPlus (licenza commerciale per uso non personale),
OpenXML SDK (verboso), CSV (non ha menu a tendina né tipi). Compatibile con
`InvariantGlobalization`: date e numeri si leggono dai tipi della cella o si interpretano
a mano (D4), mai con la cultura.

### D2. Modello generato dal server per abitazione
`GET /importazioni/modello` costruisce il file al volo:
- Foglio **Movimenti**: riga 1 intestazioni (Data, Tipo, Importo, Categoria, Modalità di
  pagamento, Fornitore, Descrizione), formato cella Data `dd/mm/yyyy`, Importo `#,##0.00`,
  100 righe pre-formattate con convalida a tendina su Tipo, Categoria, Modalità, Fornitore.
- Foglio **Elenchi** (nascosto): colonne con categorie (una colonna per Entrata e per
  Uscita), modalità e fornitori attivi; le convalide puntano a questi intervalli. La
  Categoria ha un'unica tendina con tutte le categorie attive (la coerenza con il tipo è
  verificata in anteprima, non in Excel: una tendina dipendente dal Tipo è fragile fuori
  da Excel desktop).
- Foglio **Istruzioni**: formato di data e importo, 500 righe al massimo, regole.
Alternativa: modello statico senza elenchi → l'utente deve digitare i nomi esatti, fonte
principale di errori.

### D3. Anteprima e conferma stateless
`POST /importazioni/anteprima` (multipart `file`) legge, valida e risponde:
```
{ righe: [ { riga, stato: "Valida"|"Errore"|"PossibileDuplicato", errori: string[],
             dati: { data, tipo, importo, categoriaId, modalitaPagamentoId,
                     fornitoreId, descrizione } } ],
  totali: { entrate, uscite }, righeErrore }
```
Il client conserva `dati` delle righe e le rinvia a `POST /importazioni/conferma`
(`{ righe: [dati...] }`, solo le selezionate). Il server **rivalida** ogni riga con
`MovimentoRichiestaValidator` e i controlli di anagrafica (stessa abitazione, attive,
tipo categoria coerente), poi inserisce tutto in una transazione, `CreatoDaUtenteId` =
utente corrente. Errore su una riga → 400 ProblemDetails con elenco `riga → motivi`, nulla
salvato. Alternativa: ricaricare il file alla conferma → doppio upload e nessun modo di
deselezionare i duplicati. Scelta: JSON, perché l'input è comunque rivalidato (non si
fida del client).

### D4. Lettura delle celle
- Colonne trovate per intestazione (non per posizione, senza maiuscole), così l'utente può
  riordinare le colonne; intestazioni obbligatorie mancanti → 400.
- Data: cella data di Excel; altrimenti testo `dd/MM/yyyy` o `yyyy-MM-dd`.
- Importo: cella numerica; altrimenti testo con `,` decimale e `.` migliaia (o solo `.`
  decimale se c'è un solo punto e due cifre dopo). Arrotondamento non applicato: più di
  due decimali → errore.
- Tipo: "Entrata"/"Uscita" (senza maiuscole). Nomi anagrafiche confrontati con trim e
  senza maiuscole/minuscole; anagrafica inattiva o di altra abitazione = "sconosciuta".
- Righe interamente vuote ignorate; 500 righe dati al massimo (conteggio dopo l'ultima
  riga non vuota); 1 MB al massimo; si legge solo il foglio "Movimenti" (o il primo).
- Formule: si usa il valore calcolato in cache; celle con errore Excel (`#N/D`) → errore di riga.

### D5. Possibili duplicati
Una riga valida è "PossibileDuplicato" se esiste un movimento della stessa abitazione con
stessa data, tipo, importo, modalità e categoria (una query raggruppata per l'intervallo di
date del file, confronto in memoria). Ogni movimento esistente "copre" una sola riga: due
righe identiche nel file con un solo movimento esistente → una sola segnalata. Le
possibili duplicate arrivano deselezionate nel client; la conferma non le filtra.

### D6. Endpoint (prefisso `/api/v1/abitazioni/{abitazioneId}`)

| Metodo | Path | Response |
|---|---|---|
| GET | `/importazioni/modello` | 200 `.xlsx` (`Content-Disposition: modello-movimenti.xlsx`) |
| POST | `/importazioni/anteprima` (multipart) | 200 `AnteprimaImportazioneDto`; 400 file non valido |
| POST | `/importazioni/conferma` (JSON) | 200 `{ creati }`; 400 con errori per riga |

Tutti con filtro di appartenenza all'abitazione (404 per non membri), come gli altri moduli.

### D7. Frontend
- Scheda Movimenti → menu "Importa da Excel" → pagina `movimenti/importazione/`.
- Passi: (1) "Scarica il modello" (blob con token, `@capacitor/share`/download su mobile
  come per gli altri file, se già presente un servizio; altrimenti `<a download>` con URL
  oggetto); (2) selezione file e caricamento; (3) anteprima: elenco righe con badge di
  stato e motivi in rosso, checkbox (duplicati deselezionati), riepilogo "N da importare ·
  entrate X · uscite Y", pulsante "Importa" disabilitato con righe in errore; (4) esito
  con link al mese del primo movimento.
- Offline: la pagina mostra l'avviso e disabilita le azioni (usa lo stato di rete esistente
  di `add-offline`, se già archiviato; altrimenti `navigator.onLine`).

## Risks / Trade-offs

- [Utente modifica o cancella le intestazioni] → errore chiaro "colonna X mancante" e
  rimando al modello.
- [Le tendine funzionano male in Excel mobile / LibreOffice] → la validazione server è
  l'unica fonte di verità; le tendine sono solo comodità.
- [Date in formati locali ambigui (mm/gg)] → si accetta solo `gg/mm/aaaa` e ISO nei testi;
  le celle data native sono sempre corrette.
- [File con dati personali] → non salvato, non loggato; elaborato in memoria (≤ 1 MB).
- [Doppia conferma (doppio tocco)] → pulsante disabilitato durante la richiesta;
  i possibili duplicati restano segnalati alla seconda anteprima.

## Migration Plan

1. Nessuna migration: solo nuovo codice. Deploy backend, poi PWA.
2. Rollback: revisione precedente; i movimenti importati restano come normali.

## Open Questions

- Il modello va offerto anche in CSV? (Non cambia specifiche né compiti: rimandato.)
