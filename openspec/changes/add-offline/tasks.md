# Tasks

Da sviluppare per ultima: presuppone che le change sul salvataggio dei movimenti
(`modifica-features`, `add-movimenti-ricorrenti`, `add-ripartizione-spese`) siano già
archiviate, così la coda salva il body definitivo di `MovimentoRichiesta`.

## 1. Backend: idempotenza

- [ ] 1.1 Aggiungere `Movimento.ChiaveClient` (uuid NULL) con indice UNIQUE filtrato `(AbitazioneId, ChiaveClient)` e `chiaveClient?` in `MovimentoRichiesta` (design D1). Verifica: `dotnet build` verde.
- [ ] 1.2 Migration `AddChiaveClientMovimento`, revisione SQL, applicazione locale. Verifica: `dotnet test` verde.
- [ ] 1.3 `POST /movimenti`: ricerca per chiave → 200 con il movimento esistente; intercettazione della violazione UNIQUE per gli inserimenti concorrenti; chiave ignorata in PUT. Verifica: test in `Movimenti/IdempotenzaMovimentiTests.cs` per "Primo invio", "Invio ripetuto", "Invii concorrenti" (`Task.WhenAll`), "Stessa chiave in un'altra abitazione", "Utente non membro".

## 2. Frontend: infrastruttura locale

- [ ] 2.1 `core/offline/archivio-locale.ts`: wrapper Promise su IndexedDB con database per uid e store `cache`/`coda` (D2), eliminazione del database. Verifica: spec Vitest (con `fake-indexeddb` come devDependency di test se jsdom non basta) su lettura/scrittura, separazione per uid ed eliminazione.
- [ ] 2.2 `core/offline/connettivita.service.ts`: signal `online` da `navigator.onLine`, eventi `online`/`offline` ed errori di rete segnalati dall'interceptor. Verifica: spec con eventi simulati.
- [ ] 2.3 `CacheDatiService` (D3) con timeout 8 s, origine e data; uso in categorie, modalità, utenze, `GET /me`, movimenti del mese (ultimi 6 mesi per abitazione) e bollette. Rimuovere il `dataGroup` "api" da `ngsw-config.json`. Verifica: spec "Apertura senza rete" (dati dalla cache con `salvatoIl`) e "Mese mai consultato" (errore dedicato).

## 3. Frontend: coda e sincronizzazione

- [ ] 3.1 `core/offline/coda-movimenti.service.ts` (D4): accoda, aggiorna, elimina, elenco per abitazione e mese, signal del numero in coda. Verifica: spec "Modifica prima dell'invio" ed "Eliminazione prima dell'invio".
- [ ] 3.2 `MovimentoModaleComponent`: generazione di `chiaveClient` all'apertura (stabile tra tentativi), salvataggio offline o su errore di rete in coda con il messaggio dedicato, modifica di un movimento in coda. Verifica: spec "Spesa al supermercato senza rete" e "Rete che cade durante il salvataggio".
- [ ] 3.3 `SincronizzazioneService` (D5): trigger, lock, ordine, gestione degli esiti, backoff, ripristino degli `InInvio`, toast unico degli avvisi soglia. Verifica: spec con fake timers per "Ritorno della rete", "Server non raggiungibile" (5 s, 30 s, 2 min), "App chiusa con coda", "Abitazione cambiata", "Risposta persa" (200 → rimossa), "Categoria disattivata nel frattempo" (400 → DaCorreggere e le altre proseguono), 401 con rinnovo del token.

## 4. Frontend: interfaccia

- [ ] 4.1 Intestazione con chip "Offline" e "N da sincronizzare" e pannello della coda con "Sincronizza ora". Verifica: spec "Indicatori".
- [ ] 4.2 `MovimentiPage`: sezione "Da sincronizzare", righe "Da correggere" con "Correggi"/"Scarta", nota sui totali, banner della cache. Verifica: spec "Correzione" e "Non più membro" (solo "Scarta").
- [ ] 4.3 Disabilitare offline le azioni che richiedono il server con "Serve la connessione". Verifica: spec "Azioni che richiedono la rete" su bollette e modifica di movimento sincronizzato.
- [ ] 4.4 Logout con coda: alert con le tre scelte; cancellazione di database locale e coda all'uscita confermata; `navigator.storage.persist()` alla prima scrittura in coda. Verifica: spec "Logout con coda" e "Altro account sullo stesso telefono".

## 5. Verifica integrata

- [ ] 5.1 `e2e/offline.spec.ts` (Playwright, backend simulato): `context.setOffline(true)`, registrazione di due uscite, reload offline (dati e coda presenti), ritorno online con invio e una sola chiamata `POST` per movimento anche simulando una risposta persa. Verifica: `npm run test:e2e` verde.
- [ ] 5.2 `dotnet test backend/Casa.sln`, `npm run lint`, `npm run test:unit` verdi.
- [ ] 5.3 Prova manuale sulla PWA installata (Android e iPhone): modalità aereo, inserimento, chiusura dell'app, riapertura online; disattivazione di una categoria da un altro account mentre il primo è offline.
- [ ] 5.4 Documentare in `docs/offline.md` cosa funziona offline, i limiti (nessuna modifica di dati sincronizzati, possibile pulizia dello storage su iOS) e come svuotare la coda. Verifica: documento linkato da `CacheDatiService`.
- [ ] 5.5 `openspec validate add-offline --strict` senza errori.

## Workflow follow-up

- Aggiornare `LEGGIMI-OPENSPEC.md` dopo il merge.
- Archiviare con `/opsx:archive add-offline`.
