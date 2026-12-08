# Tasks

## 1. Backend: anagrafica fornitori

- [x] 1.1 EntitÃ  `Fornitore` (`Casa.Domain`), `FornitoreConfigurazione` con alternate key `(AbitazioneId, Id)`, indice UNIQUE `(AbitazioneId, lower("Nome"))`, `DbSet` e filtro globale (design D1). Verifica: `dotnet build` verde.
- [x] 1.2 `FornitoriEndpoints` (GET elenco/dettaglio, POST, PUT con riattivazione, DELETE che cancella o disattiva) con `FornitoreRichiestaValidator` e `IUsoAnagrafiche.FornitoreUsatoAsync` (D2, D3). Verifica: test in `Anagrafiche/FornitoriTests.cs` per "Creazione fornitore", "Nome mancante", "Nome duplicato", "Fornitori condivisi tra membri", "Eliminazione di un fornitore usato/mai usato", "Riattivazione".
- [x] 1.3 Isolamento fornitori. Verifica: test in `Anagrafiche/IsolamentoAnagraficheTests.cs` per "Utente non membro" (404) e "Fornitore di un'altra abitazione" (404).

## 2. Backend: fornitore su categorie, movimenti, ricorrenze, utenze

- [x] 2.1 Colonne `FornitoreId` con FK composite e CHECK sui giroconti (Categoria, Movimento, MovimentoRicorrente, Utenza), indice `(AbitazioneId, FornitoreId, Data)` su Movimento; `Utenza.PagamentoAutomatico`; helper `VerificheFornitore` (D2). Verifica: `dotnet build` verde.
- [x] 2.2 Categorie: `fornitoreId` in richiesta, `fornitoreId`/`fornitoreNome` nel DTO. Verifica: test in `CategorieTests.cs` per "Associazione fornitore", "Rimozione fornitore", "Fornitore disattivato", "Fornitore disattivato giÃ  associato", "Fornitore di un'altra abitazione", "Categoria di sistema".
- [x] 2.3 Movimenti: `fornitoreId` in `MovimentoRichiesta`/`DatiMovimento`, DTO, filtro `fornitoreId` sul mese. Verifica: test in `MovimentiTests.cs` / `IsolamentoMovimentiTests.cs` per "Uscita con fornitore", "Giroconto con fornitore" (400), "Fornitore disattivato", "Modifica con fornitore disattivato giÃ  indicato", "Fornitore di un'altra abitazione", "Filtro per fornitore" (totali filtrati), "Filtro con fornitore di un'altra abitazione".
- [x] 2.4 Ricorrenze: `fornitoreId` in richiesta/DTO e copia in `GeneraProssima()`; avviso per fornitore disattivato in `AvvisiAsync`. Verifica: test in `Ricorrenze/` per "Affitto con fornitore", "Giroconto ricorrente con fornitore", "Fornitore di un'altra abitazione", "Fornitore disattivato" (movimento registrato + avviso).
- [x] 2.5 Utenze (**BREAKING**): `fornitore` testo â†’ `fornitoreId`, DTO con `fornitoreNome` e `pagamentoAutomatico`; validator aggiornato; rimozione di `Utenza.Fornitore`/`LunghezzaFornitore`. Verifica: test in `Bollette/UtenzeTests.cs` per "Creazione utenza luce", "Fornitore disattivato", "Fornitore disattivato giÃ  indicato", "Fornitore di un'altra abitazione", "Attivazione" e "Utenza esistente" del pagamento automatico.
- [x] 2.6 Bollette: il movimento di `Paga` riporta il fornitore dell'utenza, estraendo la costruzione del movimento di pagamento in un helper condiviso (D6). Verifica: test in `BolletteTests.cs` per "Fornitore dell'utenza" (con e senza fornitore); test esistenti del pagamento verdi.

## 3. Backend: ricorrenze collegate a un'utenza

- [x] 3.1 `MovimentoRicorrente.UtenzaId` con FK composita, CHECK `CK_MovimentoRicorrente_Coerenza` aggiornato e nuovo CHECK sull'utenza; `Bolletta.MovimentoRicorrenteId`/`DataOccorrenza` con FK composita, CHECK e indice UNIQUE filtrato (D5, D6). Verifica: `dotnet build` verde.
- [x] 3.2 Validazione ricorrenze: `utenzaId` solo per Uscita, utenza attiva (o giÃ  collegata) dell'abitazione, categoria e fornitore assenti se collegata; DTO con `utenzaId`/`utenzaNome`. Verifica: test per "Collegamento di Internet", "Entrata o giroconto collegati", "Categoria o fornitore indicati", "Utenza disattivata", "Utenza di un'altra abitazione".
- [x] 3.3 Metodo di dominio `GeneraBollettaProssima` con calcolo del periodo (`min(Occorrenza(+1) - 1, DataFine)`) e avanzamento dei contatori. Verifica: unit test in `Ricorrenze/` su periodo mensile, settimanale, annuale, fine mese e "Ultima occorrenza con data di fine"; rate a numero di occorrenze contate anche con bollette.
- [x] 3.4 `GeneratoreRicorrenze`: ramo bolletta (con pagamento automatico â†’ movimento collegato + ripartizione), `giaRegistrate` da movimenti e bollette, avvisi utenza disattivata / categoria di sistema mancante, `BolletteCreate` nell'esito (D7). Verifica: test per "Utenza senza pagamento automatico", "Utenza con pagamento automatico", "Pagamento automatico attivato dopo", "Utenza disattivata nel frattempo", "Bolletta generata due volte" (`Task.WhenAll`), "Bolletta generata eliminata", e "Generazione limitata all'abitazione" esteso alle bollette.
- [x] 3.5 Eliminazione: ricorrenza con bollette generate â†’ disattivata; utenza collegata a ricorrenze â†’ disattivata; `BollettaDto` con `movimentoRicorrenteId`/`movimentoRicorrenteNome`. Verifica: test per "Eliminazione di una ricorrenza che ha generato bollette", "Collegamento tolto", "Utenza collegata a una ricorrenza", "Annullamento di un pagamento automatico" (non rigenerata), "Bolletta generata di un'altra abitazione" (404).

## 4. Backend: migrazione

- [x] 4.1 Migration EF `AddFornitori` con tutte le colonne, CHECK e indici dei gruppi 1â€“3, piÃ¹ SQL dati che crea i fornitori dai testi delle utenze (`lower(trim())` per abitazione) e collega le utenze prima di eliminare `Utenza.Fornitore`; `Down` che ripopola il testo (Migration Plan). Verifica: revisione dello SQL generato (`dotnet ef migrations script`) e applicazione sul DB locale.
- [x] 4.2 Test della migrazione dati con Testcontainers: database alla migrazione precedente con utenze "EnergiaX"/"energiax " in due abitazioni e una senza fornitore, applicazione di `AddFornitori`. Verifica: test "Migrazione" e "Stesso fornitore in due abitazioni" verdi; `dotnet test` completo verde.

## 5. Frontend: fornitori e anagrafiche

- [x] 5.1 Modelli in `core/modelli.ts` e `anagrafiche/fornitori.service.ts` con `CacheDatiService` (chiave `<abitazioneId>:fornitori`) e invalidazione dopo le modifiche. Verifica: spec del servizio (elenco da cache offline, invalidazione dopo salvataggio).
- [x] 5.2 `FornitoriPage` + `FornitoreModaleComponent`, rotta `impostazioni/fornitori` e voce in Impostazioni: elenco, ricerca, mostra disattivati, crea/modifica/elimina/riattiva, azioni disabilitate offline. Verifica: spec per "Ricerca" e "Fornitori offline".
- [x] 5.3 Modale categoria: select "Fornitore abituale" sotto la modalitÃ  abituale (attivi + quello giÃ  associato, "Nessuno"). Verifica: spec in `categoria-modale.component.spec.ts` per "Modulo della categoria" e salvataggio di `fornitoreId`.
- [x] 5.4 Modale utenza: select fornitore al posto del campo testo e toggle "Pagamento automatico"; elenco utenze con "Addebito automatico" e nome del fornitore. Verifica: spec del modale e `bolletta-modale.component.spec.ts` aggiornata al nuovo modello.

## 6. Frontend: movimenti, ricorrenze, bollette

- [x] 6.1 Modale movimento: select fornitore (nascosta per i giroconti), proposta dal fornitore abituale della categoria con segnale "toccato a mano", nessuna proposta in modifica; la coda offline invia `fornitoreId`. Verifica: spec per "Fornitore proposto dalla categoria", "Cambio categoria senza fornitore abituale", "Fornitore scelto a mano", "Fornitore abituale disattivato", "Giroconto", "Modifica di un movimento esistente", "Movimento registrato offline".
- [x] 6.2 Elenco e filtri movimenti: "Categoria Â· Fornitore" nella riga e nel dettaglio, filtro per fornitore in `FiltriMovimentiComponent`. Verifica: spec per "Elenco con fornitore" e "Filtro per fornitore".
- [x] 6.3 Modale ricorrenza: select fornitore; select "Collega a utenza" solo per Uscita che nasconde categoria e fornitore e mostra la nota giÃ  pagata / da pagare; elenco con icona bollette e nome utenza. Verifica: spec in `ricorrenza-modale.component.spec.ts` e `ricorrenze.page.spec.ts` per "Modulo della ricorrenza" ed "Elenco".
- [x] 6.4 Generazione condivisa: spostare il flag "giÃ  generato in sessione" in un servizio usato da `MovimentiPage` e `BollettePage`; messaggio con movimenti e bollette. Verifica: spec per "Apertura dalla scheda Bollette" (una sola chiamata per abitazione nella sessione) e "Messaggio all'apertura".
- [x] 6.5 Bollette: icona ripetizione nell'elenco e "Da ricorrenza: <nome>" nel dettaglio. Verifica: spec per "Indicazione nell'elenco".

## 7. Verifica integrata

- [x] 7.1 Prova end-to-end in locale (`docker-compose` + `ng serve`): creare fornitori, associarli a una categoria, registrare un movimento con proposta del fornitore, creare la ricorrenza "Internet" collegata a un'utenza con e senza pagamento automatico e data di inizio passata, aprire la scheda Bollette. Verifica: bollette e movimenti attesi presenti, nessun doppione riaprendo l'app; `dotnet test` e `npm test` verdi; `openspec validate fornitori-collegamento-bollette --strict` verde.

## Workflow follow-up

- Archiviare la change dopo la revisione e il merge, sincronizzando le spec principali.
