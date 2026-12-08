# Tasks

## 1. Backend: flag sulla categoria

- [x] 1.1 Aggiungere `ImportoNascosto` a `Categoria` e la configurazione `HasDefaultValue(false)` in `CategoriaConfigurazione`; generare la migration `AddImportoNascostoCategoria` (`AddColumn` boolean NOT NULL default false, `Down` che elimina la colonna). Verifica: `dotnet ef migrations has-pending-model-changes` non segnala modifiche e la migration si applica al DB locale.
- [x] 1.2 Test della migration in `Casa.Tests/Migrazioni`: partendo dalla migration precedente, con categorie già presenti (anche di sistema), dopo l'aggiornamento hanno tutte `ImportoNascosto = false`, e il `Down` toglie la colonna. Verifica: il test passa con Testcontainers.
- [x] 1.3 `CategoriaRichiesta` con `bool ImportoNascosto = false` in coda e `CategoriaDto` con `ImportoNascosto`; salvarlo in POST e PUT. Verifica: test in `CategorieTests` per "Attivazione", "Disattivazione", "Richiesta senza il campo", "Categoria di sistema" e "Categoria di un'altra abitazione" (404).

## 2. Backend: flag sul movimento

- [x] 2.1 Aggiungere `bool ImportoNascosto = false` in coda a `MovimentoDto`, calcolato nella proiezione unica come `Categoria != null && Categoria.ImportoNascosto`. Verifica: test in `MovimentiTests` per "Movimento di categoria nascosta" (importo intero presente), "Movimento di categoria non nascosta", "Giroconto" e "Cambio dell'impostazione della categoria", su elenco mensile, GET per id, POST e PUT.
- [x] 2.2 Isolamento: il movimento nascosto di un'abitazione di cui l'utente non è membro risponde 404. Verifica: test in `IsolamentoMovimentiTests` ("Movimento di un'altra abitazione").

## 3. Frontend: categoria

- [x] 3.1 Modelli: `importoNascosto: boolean` in `Categoria`, `importoNascosto?: boolean` in `CategoriaRichiesta`, `importoNascosto?: boolean` in `Movimento`; aggiornare le factory dei test che costruiscono categorie o movimenti con tutti i campi. Verifica: `npx ng build` e `npm run test:unit` senza errori di tipo.
- [x] 3.2 `CategoriaModaleComponent`: controllo `importoNascosto` e `ion-toggle.importo-nascosto` "Nascondi importo nell'elenco movimenti" sotto il fornitore abituale, valorizzato in modifica e inviato nella richiesta. Verifica: spec in `categoria-modale.component.spec.ts` per "Modulo della categoria" e per la richiesta con `importoNascosto` vero e falso.

## 4. Frontend: elenco movimenti

- [x] 4.1 `MovimentiPage`: signal `mostrati` con chiavi `m:<id>` e `c:<chiaveClient>`, funzioni per sapere se una riga è nascosta (dal server per i movimenti salvati, dalla categoria in `categoriePerId` per quelli in coda) e `mostraOnasconde` con `stopPropagation`; svuotare l'insieme in `ionViewWillLeave` (aggiungere `ViewWillLeave`) e al cambio di mese o abitazione. Verifica: spec in `movimenti.page.spec.ts` per "Ritorno alla scheda".
- [x] 4.2 Template: `••••` con il segno al posto dell'importo e pulsante `ion-button.mostra-importo` (icone `eye-outline` / `eye-off-outline`, `aria-label` "Mostra importo" / "Nascondi importo") solo sulle righe nascoste, sia salvate sia in coda; registrare le icone con `addIcons`. Verifica: spec per "Elenco con importo nascosto", "Mostrare l'importo di una riga" (il modale non si apre e le altre righe restano nascoste), "Rinascondere l'importo", "Movimento in coda offline", "Categoria non nascosta" e "Totali invariati".
- [x] 4.3 Dettaglio sempre in chiaro: verificare che `MovimentoModaleComponent` mostri l'importo per un movimento con `importoNascosto` vero. Verifica: spec in `movimento-modale.component.spec.ts` per "Dettaglio sempre in chiaro".

## 5. Verifica integrata

- [x] 5.1 Prova end-to-end: un test Playwright in `e2e/` con backend simulato, con un movimento di categoria nascosta che mostra `••••`, si rivela con l'occhio e torna nascosto cambiando scheda. Poi `dotnet test`, `npm run test:unit`, `npx playwright test`, `npm run lint` (con il controllo Prettier) e `openspec validate hide-data --strict`, tutti verdi. Verifica: esito dei comandi.

## Workflow follow-up

- Prova manuale nell'app su DEV dopo il deploy.
- Archiviare il change dopo la prova, sincronizzando le spec `categorie` e `movimenti`.
