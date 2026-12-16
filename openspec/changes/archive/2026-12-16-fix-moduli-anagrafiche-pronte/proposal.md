# Proposal

## Why

Premendo «+» nei primi istanti dopo l'apertura dell'app, prima che l'abitazione corrente sia nota, il modulo di nuovo movimento o di nuova bolletta si apre con gli elenchi vuoti: nessuna modalità predefinita, nessuna utenza. Il modulo non si aggiorna dopo, e va chiuso e riaperto. Il caso è più probabile con una rete lenta o con l'API in avvio a freddo.

## What Changes

- I moduli aperti dalle pagine Movimenti e Bollette **attendono che l'abitazione corrente sia nota e le sue anagrafiche siano lette** (dal server o dal dispositivo) prima di aprirsi.
- Vale per nuovo movimento, modifica di un movimento (anche in coda), nuova bolletta, modifica di una bolletta e pagamento.
- Premendo più volte durante l'attesa si apre **un solo modulo**.
- Dopo un cambio di abitazione il modulo propone solo le anagrafiche di quella nuova, anche se aperto subito.

## Capabilities

### New Capabilities

Nessuna.

### Modified Capabilities

- `movimenti`: nuovo requisito sull'apertura del modulo con le anagrafiche pronte.
- `bollette`: lo stesso per i moduli di bolletta e pagamento.

## Impact

- **Frontend**: `movimenti.page.ts`, `bollette.page.ts`, un piccolo helper in `shared/`.
- **Test**: spec delle due pagine; e2e `soglie`, `ricerca` e `lettura-bolletta`, che oggi attendono a mano il caricamento.
- **Backend, database, API**: nessuna modifica.
- **Ordine**: va applicata dopo `add-search`, che introduce `ricerca.spec.ts` e le attese nei test.
