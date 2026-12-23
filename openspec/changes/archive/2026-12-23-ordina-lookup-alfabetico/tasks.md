# Tasks

## 1. Frontend – ordinamento nella modale di scelta

- [x] 1.1 In `frontend/src/app/shared/lookup-ricerca/scelta-modale.component.ts` aggiungere un collator di modulo `Intl.Collator('it', { sensitivity: 'base', numeric: true })` e un `computed` `ordinate` che mette in cima, nell'ordine ricevuto, le voci il cui valore non è un intero positivo (escluso `NUOVO`) e poi le voci di anagrafica ordinate per `testo`; far lavorare `trovate` su `ordinate`. Aggiornare il commento della classe. Verifica: `npm run build` in `frontend/` senza errori.
- [x] 1.2 In `scelta-modale.component.spec.ts` aggiungere i test: voci di anagrafica ricevute in disordine mostrate in ordine alfabetico; maiuscole e accenti ignorati ("Conad", "Èdison", "enel"); "Conto 2" prima di "Conto 10"; risultati della ricerca in ordine alfabetico; voci con valore `null` e `'tutte'` in cima nell'ordine ricevuto; «+ Nuovo…» in fondo anche con voci in disordine. Verifica: i nuovi test passano con `npm run test:unit` in `frontend/`.

## 2. Frontend – allineamento dei test esistenti

- [x] 2.1 Eseguire l'intera suite frontend e correggere i test che si aspettavano nella modale l'ordine del server (es. categorie o modalità per `ordine`) aggiornando solo le aspettative sull'ordine. Verifica: `npm test` e `npm run lint` in `frontend/` verdi.

## 3. Verifica integrata

- [x] 3.1 Con l'app in esecuzione, verificare a mano: campo Categoria di un nuovo movimento in ordine alfabetico anche con ordine manuale diverso; filtro Categoria dei movimenti con «Tutte» in cima; campo Fornitore con «Nessuno» in cima e «+ Nuovo…» in fondo; nuova modalità creata dal campo «Da» di un giroconto al suo posto alfabetico in «A»; campo Conto della modale modalità in ordine alfabetico mentre la pagina Conti mantiene l'ordine manuale. Verifica: tutti i casi osservati come descritto.

## Workflow follow-up

- Archiviare il change dopo la revisione e verificare che `openspec/specs/lookup-anagrafiche` e `openspec/specs/conti` riportino i requisiti aggiornati.
