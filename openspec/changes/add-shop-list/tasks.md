# Tasks

## 1. Backend – Modello dati e migration

- [x] 1.1 Aggiungere in `Casa.Domain` le entità `ListaSpesa` e `ArticoloSpesa` (D1, D2) con costanti delle lunghezze e i metodi di dominio `ArticoloSpesa.SegnaAcquistato(utenteId, adesso)` / `SegnaDaAcquistare()`; test unitari xUnit sullo stato acquistato (autore e data impostati e azzerati, idempotenza)
- [x] 1.2 Creare `ListaSpesaConfigurazione` e `ArticoloSpesaConfigurazione` (colonne, check constraint, alternate key, FK composita con cascade, `IndiceNomeUnivoco`) e registrare i `DbSet` in `CasaDbContext`; verificare che `dotnet build` passi
- [x] 1.3 Generare la migration `AddListaSpesa` con gli indici su espressione via `migrationBuilder.Sql` (UNIQUE `lower(Nome)` sulle liste, UNIQUE parziale `WHERE "AcquistatoIl" IS NULL` sugli articoli) e il `Down` simmetrico; test in `tests/Migrazioni` (Testcontainers) che verifica tabelle, vincoli e indici
- [x] 1.4 Test di infrastruttura: eliminazione di una lista elimina gli articoli in cascata; eliminazione di un'abitazione con liste e articoli acquistati riesce senza errori di FK; due articoli omonimi da acquistare nella stessa lista violano l'indice

## 2. Backend – Endpoint liste

- [x] 2.1 Creare il modulo `Casa.Api/ListaSpesa/ListaSpesaEndpoints.cs` (`IModuloAbitazione`) con DTO e `ListaSpesaRichiestaValidator`; verificare che le rotte compaiano nell'OpenAPI
- [x] 2.2 Implementare `GET /` (ordinate per nome, conteggi `daAcquistare`/`totale`), `POST /`, `PUT /{listaId}`, `DELETE /{listaId}`, con 409 sul nome duplicato (controllo + traduzione di `23505`); test di integrazione: creazione, conteggi, nome duplicato con maiuscole/spazi → 409, nome vuoto → 400, eliminazione con articoli, Membro può scrivere
- [x] 2.3 Test di isolamento sulle liste: utente non membro → 404 su tutte le rotte; Id di una lista di un'altra abitazione → 404

## 3. Backend – Endpoint articoli

- [x] 3.1 Implementare `GET /{listaId}` (articoli nell'ordine della spec), `POST/PUT/DELETE /{listaId}/articoli[/{id}]` con `ArticoloSpesaRichiestaValidator` (trim, stringhe vuote → null) e 409 sul duplicato da acquistare; test: ordine da acquistare/acquistati, validazioni nome/quantità/nota → 400, duplicato → 409 con detail, omonimo acquistato consentito, stesso nome in altra lista consentito
- [x] 3.2 Implementare `PUT /{listaId}/articoli/{id}/acquistato`; test: spunta registra autore e data, annullamento li azzera, ripetere la stessa spunta non cambia autore/data, riporto a da acquistare con omonimo → 409
- [x] 3.3 Implementare `DELETE /{listaId}/articoli/acquistati` (risposta `{ rimossi }`); test: rimuove solo gli acquistati della lista indicata e non quelli di altre liste
- [x] 3.4 Test di isolamento sugli articoli: articolo indicato con una `listaId` diversa → 404 e articolo invariato; lista di altra abitazione nella rotta → 404 e nessun articolo creato

## 4. Frontend – Servizio, navigazione e cache

- [x] 4.1 Aggiungere i modelli e `spesa/liste-spesa.service.ts` (letture via `CacheDatiService` con le chiavi di D6, scritture HTTP); spec del servizio sulle chiamate HTTP e sulla lettura da cache offline
- [x] 4.2 Aggiungere la tab "Spesa" (icona `cart`) in `tabs.page.html` e le rotte `/tabs/spesa` e `/tabs/spesa/:id` in `tabs.routes.ts`; aggiornare `tabs.page.spec.ts` e verificare in e2e che la tab bar con sei voci resti leggibile a 360 px

## 5. Frontend – Pagine

- [x] 5.1 Creare `liste-spesa.page` (elenco con "N da acquistare su M", nuova lista, rinomina, eliminazione con conferma, indicazione offline, "Serve la connessione" sulle azioni offline); spec della pagina su conteggi, errore 409 mostrato e azioni offline bloccate
- [x] 5.2 Creare `lista-spesa.page` (inserimento rapido, checkbox di spunta controllata dallo stato, acquistati barrati con autore, pull-to-refresh, "Rimuovi acquistati" con conferma, "Dati non disponibili offline"); spec su ordine, spunta, conferma rimozione, spunta offline che lascia l'articolo invariato
- [x] 5.3 Creare `articolo-modale.component` (nome, quantità, nota; nuovo e modifica, limiti di lunghezza); spec sulla validazione e sul messaggio di duplicato 409

## 6. Frontend – Stampa e WhatsApp

- [x] 6.1 Creare `spesa/esportazione-lista.ts` (`righeDaAcquistare`, `testoWhatsApp`, `linkWhatsApp`) con spec sul testo esatto degli scenari (quantità e nota opzionali, acquistati esclusi, encoding dell'URL)
- [x] 6.2 Aggiungere la dipendenza `jspdf` (versione fissata, import dinamico) e creare `spesa/pdf-lista.ts` (`generaPdfLista`: A4, titolo, data, caselle disegnate, testo spezzato, salto pagina, nome file sanificato); spec che verifica titolo, righe, assenza degli acquistati e più pagine con 80 articoli; verificare con `ng build` che `jspdf` sia in un chunk lazy
- [x] 6.3 Collegare "Stampa PDF" (condivisione file se `navigator.canShare({ files })`, altrimenti download) e "Condividi su WhatsApp" nel menu della lista, disattivati senza articoli da acquistare e disponibili offline; spec della pagina sui due percorsi di consegna del PDF e sull'apertura del link WhatsApp
- [x] 6.4 Aggiornare `docs/offline.md` con la sezione "Lista della spesa" (consultazione, stampa e condivisione offline; modifiche solo online)

## 7. Verifica d'insieme

- [x] 7.1 Eseguire `dotnet test`, `npm run lint` e `npm run test:unit` nel frontend, poi `openspec validate add-shop-list --strict`; verificare che passino tutti
- [ ] 7.2 Prova manuale nell'app: creare due liste, aggiungere articoli da due membri, spuntare e rimuovere gli acquistati, stampare il PDF e spuntare a penna una copia stampata, inviare la lista su WhatsApp da telefono, aprire la lista in modalità aereo e stamparla
