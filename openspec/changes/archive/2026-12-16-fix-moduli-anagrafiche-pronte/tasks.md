# Tasks

Nessun task Backend: API e database non cambiano.

## 1. Frontend

- [x] 1.1 Creare `shared/prima-lettura.ts` come da design; verificare con uno spec (in sospeso prima di `avvia`, risolta a lettura conclusa, nuova attesa a un secondo `avvia`)
- [x] 1.2 Usarlo in `movimenti.page.ts` per `apri` e `apriInCoda`, con una sola modale per richieste ripetute; verificare nello spec della pagina: «+» prima dell'abitazione, doppia pressione, lettura fallita, cambio di abitazione
- [x] 1.3 Usarlo in `bollette.page.ts` per `apri` e `paga`, con una sola modale per richieste ripetute; verificare nello spec della pagina: utenza preselezionata, doppia pressione, pagamento richiesto subito, cambio di abitazione

## 2. Test

- [x] 2.1 Togliere le attese manuali prima di «+» da `soglie`, `ricerca` e `lettura-bolletta` e, in `soglie` e `lettura-bolletta`, rallentare `/api/v1/me`; verificare che i tre file passino anche con `--repeat-each=10`
- [x] 2.2 Eseguire `npm run lint` e `npm test` in `frontend/`; verificare che passino (in locale su Windows Prettier va controllato con `--end-of-line auto`)
