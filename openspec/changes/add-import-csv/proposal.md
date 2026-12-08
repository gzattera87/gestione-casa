# Proposal

## Why

La maggior parte delle uscite della casa passa dal conto corrente e dalle carte: le
banche ne forniscono l'estratto conto in CSV, ma oggi ogni riga va ricopiata a mano. È il
punto in cui l'app perde dati (spese dimenticate) e tempo. Importare il file, con le
categorie proposte in automatico e senza duplicare quello che è già stato registrato,
rende i totali affidabili con pochi tocchi al mese.

## What Changes

- **Profili di importazione** per abitazione: descrivono il formato CSV di una banca
  (separatore, codifica, righe da saltare, colonne di data, descrizione e importo, oppure
  colonne separate addebiti/accrediti, formato di date e decimali) e la modalità di
  pagamento a cui le righe appartengono ("Conto BancaX"). Si creano con un'anteprima delle
  prime righe del file.
- **Importazione in due passi**: caricato il file, il sistema restituisce un'anteprima
  delle righe con tipo (entrata/uscita), categoria proposta e segnalazioni; l'utente
  corregge, sceglie le righe e conferma. Solo la conferma registra i movimenti, in
  un'unica transazione.
- **Regole di categorizzazione**: "se la descrizione contiene ESSELUNGA → Spesa
  alimentare"; "PRELIEVO → giroconto verso Contanti". Si possono creare dall'anteprima
  ("ricorda questa scelta").
- **Niente doppioni**: una riga già importata non viene mai importata due volte; una riga
  simile a un movimento inserito a mano (stessa modalità, stesso importo, data vicina) è
  segnalata come possibile duplicato e deselezionata.
- **Bollette**: una riga che corrisponde a una bolletta da pagare (stesso importo, data
  vicina alla scadenza) viene proposta come pagamento di quella bolletta invece che come
  nuovo movimento.
- Solo file CSV (fino a 2 MB e 2.000 righe). Excel e formati bancari come CBI/CAMT restano
  fuori: dall'Excel si può salvare in CSV.

## Capabilities

### New Capabilities
- `import-csv`: profili di importazione, regole di categorizzazione, anteprima e conferma
  dell'importazione dell'estratto conto, rilevamento dei duplicati e abbinamento alle
  bollette.

### Modified Capabilities
<!-- Nessuna: i movimenti importati sono movimenti normali; il pagamento di bolletta riusa il requisito esistente. -->

## Impact

- **Backend**: entità `ProfiloImportazione` e `RegolaImportazione`, colonna
  `Movimento.RiferimentoImportazione` con indice univoco, migration EF Core; modulo
  `Casa.Api/Importazioni/` (parser CSV, anteprima, conferma); il pagamento di bolletta è
  estratto in un servizio riusabile da `BolletteEndpoints` e dall'importazione.
  Dipendenza `CsvHelper` (parsing robusto di virgolette e separatori).
- **Frontend**: procedura guidata "Importa estratto conto" dalla scheda Movimenti, pagine
  profili e regole in Impostazioni.
- **Test**: xUnit + Testcontainers con file CSV di esempio di formati diversi
  (`tests/Casa.Tests/Importazioni/esempi/`), Vitest per la procedura guidata.
