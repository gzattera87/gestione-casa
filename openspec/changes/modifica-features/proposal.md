# Proposal

## Why

L'uso quotidiano dell'app ha fatto emergere tre attriti: la scheda Bollette si apre su
"Tutti gli anni" e mescola bollette vecchie con quelle che interessano; non c'è modo di
tenere sotto controllo quanto si spende per categoria rispetto a un budget; e la modalità
di pagamento va scelta a mano a ogni movimento anche quando una categoria si paga sempre
allo stesso modo (es. "Spesa alimentare" con il bancomat), cosa che per le utenze è già
risolta con la modalità abituale.

## What Changes

- **Bollette – anno corrente preselezionato**: all'apertura della scheda Bollette il filtro
  anno vale l'anno in corso; resta possibile scegliere un altro anno o "Tutti gli anni".
- **Soglie di spesa per categoria**: ogni categoria di uscita può avere da 0 a 4 soglie
  indipendenti; ciascuna ha periodo (Mensile o Annuale), importo e percentuale di avviso
  personalizzabile (1–100%). Le soglie si gestiscono nel modulo della categoria.
- **Avviso al salvataggio**: quando si salva un'uscita (nuova o modificata) o si paga una
  bolletta, la risposta riporta le soglie della categoria per cui la spesa del periodo del
  movimento (mese o anno solare) ha raggiunto il livello di avviso; l'app lo mostra con un
  toast di warning. L'avviso non blocca mai il salvataggio.
- **Modalità di pagamento abituale per categoria**: ogni categoria può indicare una modalità
  abituale opzionale. Nel nuovo movimento, scegliendo la categoria, l'app propone quella
  modalità (se l'utente non ha già scelto a mano). Nel pagamento di una bolletta, se
  l'utenza non ha una modalità abituale, si propone quella della categoria "Utenze" prima
  della predefinita dell'abitazione.
- Una modalità indicata come abituale da una categoria conta come "usata" (si disattiva
  invece di essere cancellata), come già avviene per le utenze.

Nessuna modifica è breaking: i nuovi campi API sono opzionali e i client esistenti
continuano a funzionare.

## Capabilities

### New Capabilities
- `soglie-spesa`: soglie di spesa mensili/annuali per categoria di uscita, con percentuale di
  avviso e calcolo degli avvisi quando un'uscita le raggiunge.

### Modified Capabilities
- `bollette`: l'elenco si apre filtrato sull'anno corrente; il pagamento propone la modalità
  abituale della categoria "Utenze" in assenza di quella dell'utenza; il pagamento restituisce
  gli avvisi soglia.
- `categorie`: la categoria ha una modalità di pagamento abituale opzionale e, se di uscita,
  le sue soglie di spesa.
- `movimenti`: il modulo propone la modalità abituale della categoria scelta; creazione e
  modifica di un'uscita restituiscono gli avvisi soglia.
- `modalita-pagamento`: una modalità abituale di una categoria è considerata usata.

## Impact

- **Backend**: entità `Categoria` (+ `ModalitaPagamentoId`), nuova entità `SogliaSpesa` con
  enum `PeriodoSoglia`, migrazione EF Core; `CategorieEndpoints` (DTO e richiesta con soglie e
  modalità), `MovimentiEndpoints` e `BolletteEndpoints` (avvisi nella risposta), nuovo servizio
  di calcolo avvisi; `IUsoAnagrafiche` per l'uso delle modalità.
- **Frontend**: `bollette.page.ts` (filtro iniziale), `categoria-modale` (modalità abituale ed
  editor soglie), `movimento-modale` e `movimenti.page` (proposta modalità, toast avvisi),
  `pagamento-modale` e `bollette.page` (fallback modalità, toast avvisi), `core/modelli.ts`.
- **Test**: xUnit + Testcontainers per soglie, avvisi e modalità di categoria; spec Angular
  per modali e pagina bollette; e2e Bollette da aggiornare per il filtro anno.
- Nessuna nuova dipendenza.
