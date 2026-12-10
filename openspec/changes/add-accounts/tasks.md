# Tasks — add-accounts

## 1. Backend — modello dati e migration

- [x] 1.1 Aggiungere `Conto` e `IntestatarioConto` in `Casa.Domain` e `ContoId`/`Conto` su `ModalitaPagamento`, rimuovendo `ContoAddebitoId`, `SaldoIniziale`, `DataSaldoIniziale` (design D1); il backend compila senza riferimenti ai campi rimossi (`dotnet build`).
- [x] 1.2 Configurazioni EF `ContoConfigurazione` e `IntestatarioContoConfigurazione` (alternate key, FK composite, UNIQUE `(ContoId, UtenteId)`, filtro globale per abitazione) e aggiornamento di `ModalitaPagamentoConfigurazione`; `DbSet` in `CasaDbContext`; verifica con `dotnet build`.
- [x] 1.3 Generare la migration `AddConti` e inserire lo SQL di conversione e l'indice `lower(Nome)` nell'ordine di design D7, con `Down` di ripristino; verifica `dotnet ef migrations script` senza errori.
- [x] 1.4 Test `MigrazioneContiTests` (sul modello di `MigrazioneImportoNascostoTests`): DB alla migrazione precedente con modalità Conto con titolare e saldo iniziale, carta addebitata, Satispay → dopo `AddConti` esistono il conto intestato, i collegamenti di conto e carta, Satispay senza conto, e il saldo coincide con quello calcolato prima (scenari "Conversione delle modalità di tipo Conto esistenti").

## 2. Backend — API Conti

- [x] 2.1 `ContiEndpoints` (`IModuloAbitazione`): elenco con `includiInattivi`, dettaglio con modalità collegate, creazione, modifica con sostituzione degli intestatari, riordino; `ContoRichiestaValidator` (nome, istituto, icona, precisione saldo, intestatari membri o già presenti, niente duplicati); verifica con `ContiTests` per gli scenari di "Gestione conti", "Intestatari del conto" e "Ordinamento dei conti".
- [x] 2.2 Eliminazione con disattivazione se ci sono modalità collegate (`IUsoAnagrafiche.ContoUsatoAsync`) e riattivazione via PUT `attivo = true`; verifica con test degli scenari di "Disattivazione invece di cancellazione dei conti".
- [x] 2.3 `GET /conti/saldi` in un'unica query aggregata (design D2) al posto di `SaldiEndpoints`; verifica con `SaldiContiTests` per tutti gli scenari di "Saldo corrente per conto" e "Conto senza movimenti".
- [x] 2.4 Test di isolamento `IsolamentoContiTests`: conto di un'altra abitazione → 404 su GET/PUT/DELETE, non membro → 404, `contoId` di un'altra abitazione nella modalità → 400.

## 3. Backend — modalità, dati iniziali, ripartizione

- [x] 3.1 Aggiornare `ModalitaPagamentoDto`/`Richiesta`/validator/`Applica`/proiezione (`contoId`, `contoNome`, `intestatarioUnicoContoId`; conto attivo salvo già associato; rimozione regole Carta→Conto); aggiornare `ModalitaPagamentoTests` e `ClientAnagrafiche` con gli scenari MODIFIED di "Gestione modalità di pagamento" e rimuovere i test dei requisiti eliminati.
- [x] 3.2 `DatiInizialiAnagrafiche`: conto comune "Conto corrente" con la modalità omonima collegata; verifica con `DatiInizialiTests` (scenari "Conto iniziale" e "Modalità iniziali").
- [x] 3.3 `RipartizioneMovimenti.PropostaAsync`: titolare della modalità, altrimenti intestatario unico del conto, solo se membro attuale (design D5); verifica con nuovi casi in `MovimentiRipartitiTests` per gli scenari aggiunti di "Chi ha pagato un'uscita".
- [x] 3.4 Aggiornare gli altri punti che usavano i campi rimossi (import Excel, ricorrenze, bollette, test helper) e far passare l'intera suite `dotnet test`.

## 4. Frontend — anagrafica Conti

- [x] 4.1 `core/modelli.ts`: tipi `Conto`, `ContoRichiesta`, `SaldiConti`, `ModalitaPagamento` aggiornato, rimozione di `Saldi`/`SaldoModalita`; `anagrafiche/conti.service.ts` con test `conti.service.spec.ts` sulle chiamate HTTP.
- [x] 4.2 `anagrafiche/conto-modale.component` (nome, istituto, intestatari multi-selezione tra i membri senza «+ Nuovo…», saldo iniziale e data, icona, modalità collegate in sola lettura); verifica con spec del componente (validazione nome, invio intestatari).
- [ ] 4.3 `anagrafiche/conti-anagrafica.page` con elenco, intestatari (personale/cointestato/comune), saldo in rosso se negativo, totale, riordino e swipe elimina; rotta `impostazioni/conti` in `tabs.routes.ts` e voce "Conti" in `impostazioni.page.html`; verifica con spec della pagina e navigazione manuale con `ng serve`.
- [ ] 4.4 Offline dei conti: `conti.service` legge elenco e saldi con `CacheDatiService.leggi`, la pagina mostra il banner con la data se l'origine è la cache e "Dati non disponibili offline" senza cache, le azioni di scrittura sono disabilitate offline con "Serve la connessione" (anche «+ Nuovo…» nella modale modalità); verifica con spec del service e della pagina sugli scenari della capability `offline` e prova manuale in modalità aereo.

## 5. Frontend — modalità di pagamento e ripartizione

- [x] 5.1 `modalita-modale`: rimozione di saldo iniziale e conto di addebito, nuovo campo Conto per tutti i tipi con lookup e «+ Nuovo…» che apre `conto-modale` (scenario "Nuovo conto dalla modalità"); verifica con spec del componente.
- [x] 5.2 `modalita-pagamento.page` e service: rimozione di saldi e totale, sottotitolo "· su <conto>", testo del suggerimento aggiornato; aggiornare `modalita-pagamento.service.spec.ts`.
- [x] 5.3 `ripartizione/divisione.ts`: pagatore proposto `titolareUtenteId ?? intestatarioUnicoContoId` se membro attuale; aggiornare i test di `divisione` e `movimento-modale.component.spec.ts` con gli stessi casi del punto 3.3.
- [x] 5.4 Aggiornare gli spec esistenti che costruiscono modalità con i campi rimossi (categoria, ricorrenza, pagamento, movimento) e far passare `npm test` e `ng build`.

## 6. Verifica d'insieme

- [ ] 6.1 Prova end-to-end in locale (docker-compose + `ng serve`): creare un conto cointestato, collegarvi due modalità, registrare entrata, uscita e giroconto e controllare il saldo in Impostazioni → Conti; `openspec validate add-accounts --strict` senza errori.

## Workflow follow-up

- Prima del deploy, estrarre da Neon le modalità non di tipo Conto con saldo iniziale ≠ 0 (design, Migration Plan).
- Archiviare la change dopo il merge.
