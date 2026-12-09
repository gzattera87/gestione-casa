# Tasks

## 1. Backend: modello Excel

- [x] 1.1 Aggiungere `ClosedXML` a `Casa.Api.csproj`; creare `Casa.Api/Importazioni/GeneratoreModello` (fogli Movimenti, Elenchi nascosto, Istruzioni; formati cella; convalide a tendina su Tipo, Categoria, Modalità, Fornitore; solo anagrafiche attive). Verifica: test unitario che riapre il file generato e controlla intestazioni, convalide e che una categoria disattivata non sia negli elenchi (scenari "Scarico del modello", "Menu a tendina aggiornati").
- [x] 1.2 `GET /importazioni/modello` registrato come `IModuloAbitazione`, con nome file e content type `.xlsx`. Verifica: test API con Testcontainers: 200 con file valido; non membro → 404.

## 2. Backend: anteprima

- [x] 2.1 `LettoreModello`: lettura per intestazione, interpretazione di data (cella o testo `dd/MM/yyyy`/ISO), importo (numero o testo con virgola/punti), tipo, righe vuote ignorate, limiti 1 MB / 500 righe, celle con errore. Verifica: test unitari con file generati in memoria per ogni scenario di "Data e importo letti come in Excel" e "File non valido".
- [x] 2.2 `ValidatoreRighe`: risolve categoria, modalità, fornitore per nome (attivi, stessa abitazione, categoria coerente col tipo) e applica `DatiMovimentoValidator`, restituendo errori per riga. Verifica: test "Riga con errori" (due motivi), "Categoria di tipo diverso", anagrafica disattivata.
- [x] 2.3 Rilevamento dei possibili duplicati (D5) ed endpoint `POST /importazioni/anteprima` con totali. Verifica: test API "File valido" (12 righe, nessun movimento creato), "Possibile duplicato", due righe identiche con un solo esistente.

## 3. Backend: conferma

- [x] 3.1 `POST /importazioni/conferma`: rivalida ogni riga, inserisce in un'unica transazione con `CreatoDaUtenteId`, nessuna divisione né `PagatoDa`; risposta `{ creati }`. Verifica: test API "Conferma" (movimenti creati e visibili nell'elenco mensile con i totali), "Anagrafica disattivata nel frattempo" (400, nulla salvato), "Duplicati inclusi consapevolmente", lista vuota 400.
- [x] 3.2 Nessun log di importi o descrizioni e nessun salvataggio del file. Verifica: revisione del codice con ricerca di `ILogger` nel modulo; test che il modulo non scrive file temporanei.

## 4. Frontend

- [x] 4.1 `ImportazioneService`: scarico modello (blob con token, salvataggio file), `anteprima(file)` multipart, `conferma(righe)`. Verifica: test del servizio con `HttpTestingController` (URL, metodo, corpo, blob).
- [x] 4.2 Voce "Importa da Excel" nella scheda Movimenti e rotta `movimenti/importazione`; avviso offline con azioni disabilitate. Verifica: test del componente (voce presente; offline → azioni disabilitate).
- [x] 4.3 Pagina a passi: scarico modello, selezione file, anteprima con badge di stato, motivi, checkbox (duplicati deselezionati), riepilogo e pulsante "Importa" disabilitato con errori o senza selezione, esito con link al mese. Verifica: test del componente sugli scenari "Conferma bloccata da errori", "Nessuna riga selezionata", "Possibile duplicato" e esito; `npm run lint` verde.

## 5. Verifica finale e documentazione

- [ ] 5.1 Prova manuale end to end con Excel e LibreOffice: scarica, compila 5 righe (una con errore), correggi, ricarica, importa. Verifica: i movimenti compaiono nei mesi giusti con totali corretti.
- [x] 5.2 Aggiornare `docs/` con la guida "Importare spese da Excel" (modello, formati, limiti). Verifica: file in `docs/` presente e linkato dal README o indice docs esistente.
