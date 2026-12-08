# Proposal

## Why

Alcuni movimenti sono riservati (es. stipendio, regali, spese personali): chi guarda lo schermo
del telefono mentre si scorre la scheda Movimenti non deve leggerne l'importo. Oggi ogni importo
dell'elenco è sempre in chiaro.

## What Changes

- Nuova proprietà della categoria, per categorie di entrata e di uscita: **"Nascondi importo"**
  (falsa per default, anche per le categorie esistenti e quelle di sistema).
- Ogni movimento restituito dall'API indica se il suo importo va nascosto, in base alla categoria.
  I giroconti, che non hanno categoria, non sono mai nascosti.
- Nell'**elenco della scheda Movimenti** l'importo dei movimenti di una categoria con
  "Nascondi importo" compare mascherato (`••••`). Accanto c'è un pulsante a occhio che lo mostra
  o lo rinasconde solo per quella riga, come in un campo password. Lo stesso vale per i
  movimenti in coda offline.
- Gli importi mostrati tornano nascosti quando si lascia la scheda Movimenti.
- Il **dettaglio** del movimento (modulo di modifica) mostra sempre l'importo in chiaro.
- I **totali del mese** (entrate, uscite, saldo) restano invariati e sempre visibili.
- Fuori dall'elenco dei movimenti non cambia nulla: dashboard, bollette e ricorrenze mostrano
  gli importi come oggi.
- Nessuna modifica che rompa la compatibilità: il nuovo campo nella richiesta della categoria è
  facoltativo, e se omesso vale `false`.

## Capabilities

### New Capabilities

Nessuna.

### Modified Capabilities

- `categorie`: nuovo requisito "Importo nascosto nell'elenco" (proprietà della categoria e campo
  nel modulo).
- `movimenti`: nuovo requisito "Importi nascosti nell'elenco" (mascheramento per riga con il
  pulsante a occhio, dettaglio sempre in chiaro, totali invariati).

## Impact

- **Backend**:
  - colonna `ImportoNascosto` su `Categoria`, con migration EF Core;
  - `CategoriaDto` e `CategoriaRichiesta` con il nuovo campo;
  - `MovimentoDto` con il campo calcolato `ImportoNascosto` in tutti gli endpoint che
    restituiscono movimenti.
- **Frontend**:
  - modelli `Categoria`, `CategoriaRichiesta` e `Movimento`;
  - modulo della categoria con un toggle;
  - elenco in `MovimentiPage`, per le righe dal server e per quelle in coda offline.
- **Dati offline**: i mesi salvati prima dell'aggiornamento non hanno il nuovo campo e mostrano
  gli importi in chiaro fino alla successiva lettura online.
