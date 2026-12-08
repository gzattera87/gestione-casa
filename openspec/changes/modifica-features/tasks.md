# Tasks

## 1. Frontend – Bollette su anno corrente

- [x] 1.1 In `frontend/src/app/bollette/bollette.page.ts` inizializzare `filtri` con `{ anno: new Date().getFullYear() }`; verificare con una spec Angular (nuova `bollette.page.spec.ts`) che al primo caricamento `BolletteService.elenco` sia chiamato con l'anno corrente e che scegliendo "Tutti gli anni" (`anno: null`) venga richiamato senza anno
- [x] 1.2 Aggiungere in `frontend/e2e` (o in `app.spec.ts`) un caso che apre la scheda Bollette e verifica che il select anno mostri l'anno corrente; verificare con `npx playwright test`

## 2. Backend – Modello dati e migrazione

- [x] 2.1 Creare enum `PeriodoSoglia` (Mensile = 1, Annuale = 2) ed entità `SogliaSpesa : Entita, IDiAbitazione` in `Casa.Domain`; aggiungere `Categoria.ModalitaPagamentoId`/`ModalitaPagamento` e `Categoria.Soglie`; verificare che la soluzione compili (`dotnet build backend/Casa.sln`)
- [x] 2.2 Configurare in `Casa.Infrastructure/Configurazioni` `SogliaSpesaConfigurazione` (FK composita su Categoria con cascade, check su Periodo/Importo/PercentualeAvviso, indice) e la FK composita `NoAction` della modalità in `CategoriaConfigurazione`; aggiungere `DbSet<SogliaSpesa>` e controllare che esista un indice movimenti utile a `(AbitazioneId, CategoriaId, Data)`, altrimenti aggiungerlo
- [x] 2.3 Generare la migrazione `AddSoglieModalitaCategoria` con `dotnet ef migrations add`, rivederne l'SQL (`dotnet ef migrations script`) e verificare che si applichi su un DB Testcontainers (i test esistenti passano con `dotnet test backend/Casa.sln`)
- [x] 2.4 Test xUnit di vincolo DB: inserimento diretto di una soglia con importo 0 o percentuale 120 fallisce; eliminazione fisica di una categoria mai usata cancella le sue soglie

## 3. Backend – Categorie: modalità abituale e soglie

- [x] 3.1 Estrarre `VerificaModalitaAsync` da `UtenzeEndpoints` in un helper condiviso e usarlo in utenze (comportamento invariato: i test `UtenzeTests` passano)
- [x] 3.2 Estendere `CategoriaDto`/`CategoriaRichiesta` con `modalitaPagamentoId`, `modalitaPagamentoNome`, `soglie` e i record `SogliaSpesaDto`/`SogliaSpesaRichiesta`; validatore: max 4, importo > 0 scala 12,2, percentuale 1–100, nessuna soglia su Entrata; verificare con test in `CategorieTests.cs` per gli scenari "Più di quattro soglie", "Valori non validi", "Soglia su entrata", "Cambio tipo con soglie"
- [x] 3.3 Implementare in `Crea`/`Modifica` la sostituzione delle soglie (aggiorna per Id, crea, elimina mancanti; `soglie: null` in PUT = invariate; Id estraneo → 400) e la modalità abituale; `Elenco`/`Dettaglio` includono soglie e nome modalità; verificare con test "Definizione soglie", "Rimozione di tutte le soglie", "Associazione modalità", "Rimozione modalità", "Modalità disattivata", "Categoria di sistema"
- [x] 3.4 Aggiornare `UsoAnagraficheMovimenti.ModalitaPagamentoUsataAsync` per considerare le categorie; verificare con un test in `UsoAnagraficheTests.cs` (scenario "Modalità abituale di una categoria": la modalità viene disattivata, non cancellata)
- [x] 3.5 Test di isolamento in `IsolamentoAnagraficheTests.cs`: soglie su categoria di un'altra abitazione → 404; modalità di un'altra abitazione → 400

## 4. Backend – Avvisi soglia

- [x] 4.1 Implementare il servizio `IAvvisiSoglia` (somma uscite della categoria nel mese/anno della data, confronto decimal `speso*100 >= importo*percentuale`, `percentualeRaggiunta` per difetto, `superata`) e `AvvisoSogliaDto`; registrarlo in DI; verificare con test di servizio sugli scenari "Soglia mensile", "Movimento retrodatato", "Sotto il livello di avviso", "Soglia superata", "Più soglie raggiunte"
- [x] 4.2 Aggiungere `AvvisiSoglia` a `MovimentoDto` (vuoto di default) e calcolarlo dopo il salvataggio in `MovimentiEndpoints.Crea`/`Modifica`; verificare con test in `MovimentiTests.cs` ("Livello di avviso raggiunto", "Entrata o giroconto" senza avvisi)
- [x] 4.3 Aggiungere `AvvisiSoglia` a `BollettaDto` e calcolarlo in `BolletteEndpoints.Paga`; verificare con un test in `BolletteTests.cs` (scenario "Pagamento bolletta" sulla categoria "Utenze")
- [x] 4.4 Test di isolamento: uscite di un'altra abitazione in una categoria omonima non contribuiscono alla spesa (scenario "Spesa di un'altra abitazione")

## 5. Frontend – Categorie

- [x] 5.1 Aggiornare `core/modelli.ts` (`Categoria` con `modalitaPagamentoId`, `modalitaPagamentoNome`, `soglie`; tipi `SogliaSpesa`, `PeriodoSoglia`, `AvvisoSoglia`; `avvisiSoglia` su `Movimento` e `Bolletta`) e `categorie.service.ts`; verificare con `categorie.service.spec.ts` che il body inviato contenga soglie e modalità
- [x] 5.2 In `categoria-modale` aggiungere il select "Modalità abituale" (modalità attive più quella già associata, opzione "Nessuna"); verificare con `categoria-modale.component.spec.ts`
- [x] 5.3 In `categoria-modale` aggiungere la sezione soglie (FormArray: periodo, importo, percentuale con default Mensile/80%, rimuovi, "Aggiungi soglia" disabilitato a 4, sezione nascosta per Entrata e svuotata al passaggio a Entrata); verificare con spec sugli scenari "Aggiunta soglia", "Limite raggiunto", "Categoria di entrata"
- [x] 5.4 Mostrare nell'elenco `categorie.page.html` un'indicazione sintetica (es. icona/nota "2 soglie") per le categorie con soglie; verificare visivamente con `ionic serve`

## 6. Frontend – Movimenti, bollette e avvisi

- [x] 6.1 In `movimento-modale` proporre la modalità abituale della categoria scelta (solo nuovo movimento, flag `modalitaToccata` alzato solo da scelta utente, fallback alla predefinita se assente o disattivata); verificare con `movimento-modale.component.spec.ts` gli scenari "Modalità proposta dalla categoria", "Cambio categoria", "Scelta manuale prevale", "Modifica di un movimento esistente", "Modalità abituale disattivata"
- [x] 6.2 Creare `shared/avvisi-soglia.ts` con il testo dell'avviso (mese/anno, "oltre la soglia", importi in formato it-IT); verificare con una spec unitaria che produca "Spesa alimentare: 250,00 € su 300,00 € questo mese (83%)"
- [x] 6.3 In `movimenti.page.ts` leggere il movimento restituito dal modale e mostrare un toast `warning` con gli avvisi; verificare con una spec della pagina o manualmente con `ionic serve`
- [x] 6.4 In `bollette.page.ts`/`pagamento-modale` passare la modalità abituale della categoria di sistema ("Utenze" o "Rimborsi utenze") e applicare l'ordine utenza → categoria → predefinita; mostrare gli `avvisiSoglia` del pagamento in toast; verificare con `pagamento-modale.component.spec.ts` (scenario "Modalità proposta dalla categoria")

## 7. Verifica integrata

- [x] 7.1 Eseguire `dotnet test backend/Casa.sln`, `npm test` e `npm run lint` nel frontend e i test e2e; tutti verdi
- [ ] 7.2 Prova manuale end-to-end: definire soglia mensile 100 € avviso 80% su una categoria con modalità abituale, registrare uscite fino a superarla verificando modalità proposta e toast; pagare una bolletta e verificare avviso su "Utenze"
- [x] 7.3 `openspec validate modifica-features --strict` senza errori

## Workflow follow-up

- Archiviare il change dopo la revisione e il merge della PR (`/openspec-archive-change`).
