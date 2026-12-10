# Tasks

## 1. Backend – Regola di proprietà delle entrate

- [x] 1.1 Creare `Casa.Infrastructure/Movimenti/VisibilitaEntrate.cs` con `ModalitaPerEntrate(utenteId)` e `Visibile(utenteId)` (D1) e l'helper di sostituzione del parametro; verificare con un test xUnit + Testcontainers (`Movimenti/VisibilitaEntrateTests.cs`) i sei casi dello scenario "Proprietà di un'entrata" più rimborso di bolletta, e che la query generata (`ToQueryString`) sia unica
- [x] 1.2 Aggiungere a `ModalitaPagamentoDto` il campo `UtilizzabilePerEntrate` calcolato per l'utente corrente nella proiezione (D5); verificare con un test in `Anagrafiche/ModalitaPagamentoTests.cs` per conto personale, cointestato, comune e modalità senza conto con/senza titolare

## 2. Backend – Movimenti

- [x] 2.1 Applicare `Visibile` a elenco e totali in `MovimentiEndpoints.Elenco`; verificare con test in `Movimenti/VisibilitaEntrateMovimentiTests.cs` gli scenari "Entrate di altri escluse" e "Filtro per membro sulle entrate di altri"
- [x] 2.2 Applicare `Visibile` a dettaglio, modifica (caricamento) ed eliminazione → 404 per le entrate di altri; verificare con test per GET, PUT e DELETE sullo "Stipendio" di un altro membro e che un'uscita di un altro resti modificabile
- [x] 2.3 Estendere `VerificaRiferimentiAsync` con l'utente corrente: un'entrata con modalità non utilizzabile → 400 su `modalitaPagamentoId`, in creazione e modifica (anche cambio di tipo da Uscita a Entrata); verificare con test, incluso il 400 esistente per modalità di un'altra abitazione e che i rimborsi di bolletta restino possibili su qualsiasi modalità (test in `Bollette`)
- [x] 2.4 Verificare con un test che la proprietà sia calcolata al momento: aggiungere un intestatario a un conto o spostare una modalità rende visibili/invisibili le entrate già registrate

## 3. Backend – Import

- [x] 3.1 Caricare in `AnagraficheAttive` gli Id delle modalità utilizzabili per le entrate dell'utente e aggiungere l'errore di riga in `ValidatoreRighe.Valida` (D3); verificare con un test in `Importazioni` che la riga "Entrata" su "Bonifico Mario" importata da Anna sia scartata e quella di Mario accettata

## 4. Backend – Dashboard entrate

- [x] 4.1 Estrarre da `Spese` l'aggregazione per anno/mese/categoria in un helper riusabile e aggiungere `EntrateAnnoDto` e `GET /dashboard/entrate` (D4); verificare con `Dashboard/EntrateTests.cs` gli scenari "Entrate di gennaio", "Uscite e giroconti esclusi", "Confronto con l'anno precedente", "Rimborso di bolletta", "Anno non valido", e che `SpeseTests` restino verdi
- [x] 4.2 Aggiungere a `Dashboard/IsolamentoDashboardTests.cs` il 404 per utente non membro su `/dashboard/entrate` e che i dati di un'altra abitazione non compaiano; verificare con `dotnet test`

## 5. Frontend

- [x] 5.1 Aggiungere `EntrateAnno` e `utilizzabilePerEntrate` in `core/modelli.ts` e `DashboardService.entrate(anno)`; verificare con `dashboard.service.spec.ts` (URL e parametro `anno`)
- [x] 5.2 Pagina Dashboard: caricare le entrate con spese e utenze, riquadro "Entrate {anno}" con variazione, card "Entrate mensili per categoria", nota se non ci sono entrate, `vuota()` che considera anche le entrate; verificare con `dashboard.page.spec.ts` gli scenari "Entrate nella dashboard", "Solo entrate" e "Nessuna entrata visibile"
- [x] 5.3 `movimento-modale`: con tipo Entrata proporre solo modalità `utilizzabilePerEntrate` (più quella già associata in modifica), svuotare la modalità non utilizzabile al passaggio a Entrata, applicare predefinita/abituale solo se utilizzabile; verificare con `movimento-modale.component.spec.ts` gli scenari di "Modalità proposte per le entrate"
- [x] 5.4 Aggiornare l'e2e `frontend/e2e/dashboard.spec.ts` con la sezione Entrate (mock della nuova API) e verificare che passi

## 6. Verifica d'insieme

- [x] 6.1 Eseguire `dotnet test`, i test unitari Angular e `openspec validate add-dashboard-incomes --strict`, tutti verdi
- [ ] 6.2 Prova manuale con due utenti sulla stessa abitazione: ciascuno vede in Dashboard e Movimenti solo le proprie entrate e quelle condivise
