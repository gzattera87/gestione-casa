# Tasks

Prerequisito consigliato: `modifica-features` archiviata (questa change ne riusa le regole
di validazione dei movimenti e non deve calcolare gli avvisi soglia nella generazione).

## 1. Backend: dominio e calendario

- [ ] 1.1 Creare in `Casa.Domain` l'enum `FrequenzaRicorrenza` (Settimanale = 1, Mensile = 2, Annuale = 3) e `CalendarioRicorrenza.Occorrenza(inizio, frequenza, intervallo, n)` (design D3). Verifica: test xUnit `Ricorrenze/CalendarioRicorrenzaTests.cs` con gli scenari "Fine mese", "Ogni tre mesi", "Annuale dal 29 febbraio", "Settimanale".
- [ ] 1.2 Creare l'entità `MovimentoRicorrente : Entita, IDiAbitazione` (D1) e aggiungere a `Movimento` `MovimentoRicorrenteId`, `MovimentoRicorrente` e `DataOccorrenza` (D2). Verifica: `dotnet build backend/Casa.sln` verde.

## 2. Backend: persistenza e migration

- [ ] 2.1 `MovimentoRicorrenteConfigurazione`: colonne, check (coerenza come `Movimento`, intervallo, fine/numero esclusivi), FK composite NoAction, chiave alternativa `(AbitazioneId, Id)`, indice `(AbitazioneId, Attiva, ProssimaData)`, UNIQUE sul nome case-insensitive; in `MovimentoConfigurazione` la FK composita verso la ricorrenza, il check sulle due colonne e l'indice UNIQUE filtrato `(MovimentoRicorrenteId, DataOccorrenza)`; `DbSet` nel contesto.
- [ ] 2.2 Generare la migration `AddMovimentiRicorrenti` (`dotnet ef migrations add`), rivedere l'SQL con `dotnet ef migrations script` e applicarla al DB locale (task VS Code "db: migrations"). Verifica: `dotnet test` verde.
- [ ] 2.3 Test di vincolo DB in `Ricorrenze/RicorrenzeDbTests.cs`: due movimenti con stessa ricorrenza e stessa `DataOccorrenza` falliscono; giroconto senza destinazione rifiutato dal check.
- [ ] 2.4 Aggiornare `IUsoAnagrafiche` perché categorie e modalità usate da una ricorrenza risultino usate. Verifica: test in `UsoAnagraficheTests.cs` (modalità usata solo da una ricorrenza → disattivata, non cancellata).

## 3. Backend: API ricorrenze

- [ ] 3.1 Estrarre da `MovimentoRichiestaValidator` le regole comuni ai dati del movimento e usarle in `RicorrenzaRichiestaValidator` (+ intervallo, fine/numero). Verifica: i test esistenti di `MovimentiTests` restano verdi; nuovi test "Fine e numero di occorrenze insieme", "Dati del movimento non validi".
- [ ] 3.2 Creare `Casa.Api/Ricorrenze/RicorrenzeEndpoints : IModuloAbitazione` con GET elenco/dettaglio, POST, PUT (D6), `prossimeDate` e `arretrati` calcolati; registrarlo in `Program.cs`. Verifica: test "Affitto mensile", "Rate", "Nome duplicato", "Nuova ricorrenza con categoria disattivata".
- [ ] 3.3 Implementare DELETE (cancellazione o disattivazione), `salta`, `sospendi`, `riattiva` (D5). Verifica: test "Salta prossima occorrenza", "Rata saltata", "Riattivazione con arretrati", "Eliminazione di una ricorrenza usata/mai usata".

## 4. Backend: generazione

- [ ] 4.1 Creare `Calendario.OggiItalia(TimeProvider)` (Europe/Rome) se non esiste e `IGeneratoreRicorrenze` (D4) con `FOR UPDATE SKIP LOCKED` e limite di 400 occorrenze per chiamata. Verifica: test con `FakeTimeProvider` per "Prima apertura dopo la scadenza", "Più occorrenze arretrate", "Occorrenza futura", "Fine raggiunta".
- [ ] 4.2 Esporre `POST /ricorrenze/esegui` con `EsecuzioneDto` e gli avvisi per anagrafiche disattivate. Verifica: test "Modalità disattivata".
- [ ] 4.3 Test di concorrenza: due chiamate `esegui` in parallelo (`Task.WhenAll`) producono un solo movimento per occorrenza; test "Movimento generato eliminato" non rigenera.
- [ ] 4.4 Aggiungere `movimentoRicorrenteId` e `ricorrenzaNome` a `MovimentoDto`. Verifica: test "Modifica di un movimento generato" (la ricorrenza non cambia).
- [ ] 4.5 Test di isolamento in `Ricorrenze/IsolamentoRicorrenzeTests.cs`: non membro → 404; ricorrenza di altra abitazione → 404; categoria di altra abitazione → 400; generazione limitata all'abitazione della rotta.

## 5. Frontend

- [ ] 5.1 Modelli in `core/modelli.ts` (`Ricorrenza`, `FrequenzaRicorrenza`, `Esecuzione`; `movimentoRicorrenteId`/`ricorrenzaNome` su `Movimento`) e `anagrafiche/ricorrenze.service.ts`. Verifica: spec Vitest del servizio sui path e sui body.
- [ ] 5.2 Creare `shared/calendario-ricorrenza.ts` (port di D3) e `testoRipetizione()` ("ogni mese il 5", "ogni 3 mesi", "ogni anno il 15/03", "ogni 2 settimane"). Verifica: spec Vitest con gli stessi casi del task 1.1.
- [ ] 5.3 `anagrafiche/ricorrenza-modale.component` con i campi del movimento, la sezione Ripetizione (fine: nessuna / data / numero) e l'anteprima delle prossime 3 date. Verifica: spec per "Anteprima" e per il cambio tipo (giroconto mostra la destinazione).
- [ ] 5.4 `anagrafiche/ricorrenze.page` con elenco, stato, azioni Salta / Sospendi / Riattiva (con scelta arretrati) / Elimina; voce in Impostazioni e rotta in `tabs.routes.ts`. Verifica: spec della pagina per "Elenco".
- [ ] 5.5 In `MovimentiPage` chiamare `esegui` alla prima apertura per abitazione nella sessione, ricaricare e mostrare i toast; icona e "Da ricorrenza: …" nei movimenti generati. Verifica: spec della pagina (una sola chiamata per abitazione, toast solo se `movimentiCreati > 0`).

## 6. Verifica integrata

- [ ] 6.1 `e2e/ricorrenze.spec.ts` (Playwright, backend simulato con `page.route`): creazione di una ricorrenza con anteprima, apertura Movimenti con toast di generazione. Verifica: `npm run test:e2e` verde.
- [ ] 6.2 `dotnet test backend/Casa.sln`, `npm run lint`, `npm run test:unit` verdi.
- [ ] 6.3 Prova manuale su DEV: ricorrenza con data di inizio nel passato di 2 mesi → alla riapertura 3 movimenti registrati, nessun duplicato riaprendo da un secondo dispositivo.
- [ ] 6.4 `openspec validate add-movimenti-ricorrenti --strict` senza errori.

## Workflow follow-up

- Aggiornare `LEGGIMI-OPENSPEC.md` (modello dati e prossime change) dopo il merge.
- Archiviare con `/opsx:archive add-movimenti-ricorrenti` dopo la review.
