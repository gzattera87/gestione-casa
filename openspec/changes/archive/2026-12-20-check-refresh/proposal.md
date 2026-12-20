# Proposal

## Why

Su telefono, trascinando verso il basso la pagina Movimenti per aggiornarla, l'app si ricarica per intero e chiede di nuovo l'impronta / Face ID. La pagina non ha un proprio aggiornamento a trascinamento, quindi il gesto passa al browser; una ricarica a pagina visibile richiede la biometria, come previsto dalle specifiche.

## What Changes

- La pagina Movimenti ha il "trascina per aggiornare": rilegge movimenti, totali e anagrafiche e invia i movimenti in coda, senza ricaricare l'app.
- In tutta l'app il gesto del browser "trascina per ricaricare" è disattivato: nessuna pagina si ricarica per errore. Sulle pagine senza aggiornamento proprio il trascinamento non fa nulla.
- Lo sblocco biometrico non cambia: la ricarica esplicita (menu del browser, F5) a pagina visibile continua a chiedere la verifica.

## Capabilities

### New Capabilities

Nessuna.

### Modified Capabilities

- `movimenti`: nuovo requisito per l'aggiornamento dell'elenco trascinando verso il basso.
- `navigazione`: nuovo requisito per cui trascinare verso il basso non ricarica l'app.

## Impact

- `frontend/src/app/movimenti/movimenti.page.ts`, `.html` e `.spec.ts`.
- `frontend/src/global.scss`.
- Nessuna modifica a backend, API, database o dipendenze.
