# Tasks

Prerequisito consigliato: `modifica-features` archiviata (il pagamento bolletta estratto in
servizio deve includere gli avvisi soglia).

## 1. Backend: modello e migration

- [ ] 1.1 Entità `ProfiloImportazione` e `RegolaImportazione` (`IDiAbitazione`), enum `CodificaFile` e `ApplicaRegola`; `Movimento.RiferimentoImportazione` (design D1–D3). Verifica: `dotnet build` verde.
- [ ] 1.2 Configurazioni EF con check (forme dell'importo, categoria xor destinazione, separatori ammessi), FK composite NoAction, UNIQUE sui nomi/testi case-insensitive, indice UNIQUE filtrato `(AbitazioneId, RiferimentoImportazione)`.
- [ ] 1.3 Migration `AddImportazioneCsv`, revisione SQL, applicazione locale. Verifica: `dotnet test` verde; test DB sul check delle colonne importo e sull'indice univoco del riferimento.
- [ ] 1.4 `IUsoAnagrafiche`: categorie e modalità usate da profili o regole risultano usate. Verifica: test in `UsoAnagraficheTests.cs`.

## 2. Backend: profili e regole

- [ ] 2.1 `Casa.Api/Importazioni/ProfiliEndpoints` e `RegoleEndpoints` (CRUD, validatori). Verifica: test "Profilo per la banca", "Colonne di importo incoerenti", nome duplicato 409, regola con categoria e destinazione insieme 400.
- [ ] 2.2 Aggiungere `CsvHelper` e `System.Text.Encoding.CodePages`; implementare `LettoreCsv` (codifica, BOM, separatore, righe da saltare) e il riconoscimento di separatore e codifica (D6). Verifica: test con i file di `tests/Casa.Tests/Importazioni/esempi/` (almeno 5 formati: `;`+virgola, `,`+punto, addebiti/accrediti, Windows-1252, righe di saldo finali).
- [ ] 2.3 `POST /importazioni/lettura-grezza`. Verifica: test "Lettura grezza per scegliere le colonne".

## 3. Backend: anteprima

- [ ] 3.1 `InterpreteRighe`: data con `FormatoData`, importo con separatore decimale e migliaia, segno/addebiti/accrediti/inversione, scarti con motivo, limiti 2 MB e 2.000 righe. Verifica: test "Estratto conto mensile", "Codifica Windows-1252", "Addebiti e accrediti separati", "Carta con spese positive", "File troppo grande".
- [ ] 3.2 Calcolo del riferimento (D3) con indice di occorrenza. Verifica: test unitari (stessa riga due volte → riferimenti diversi; stesso file → stessi riferimenti).
- [ ] 3.3 Applicazione delle regole (priorità, testo più lungo, normalizzazione accenti, coerenza di tipo). Verifica: test "Supermercato", "Prelievo", "Categoria non coerente".
- [ ] 3.4 Stati `GiaImportata`, `PossibileDuplicato` (±3 giorni, consumo uno a uno) e `Bolletta` (−20/+10 giorni, la più vicina) ed endpoint `POST /importazioni/anteprima`. Verifica: test "Estratti sovrapposti", "Spesa già inserita a mano", "Addebito della bolletta" (proposta), "Profilo con modalità disattivata".

## 4. Backend: conferma

- [ ] 4.1 Estrarre il pagamento bolletta da `BolletteEndpoints.Paga` in `IPagamentoBollette` riusabile (con riferimento di importazione opzionale). Verifica: i test esistenti di `BolletteTests` restano verdi.
- [ ] 4.2 `POST /importazioni/conferma` (D5): ricalcolo dei riferimenti, validazione con le regole del movimento, transazione unica, righe già importate saltate, creazione delle regole richieste, soglie raggiunte riepilogate. Verifica: test "Importazione riuscita", "Riga senza categoria" (nessun salvataggio), "Due spese identiche nello stesso giorno", "Importazione concorrente", "Ricorda la scelta", "Scelta di un nuovo movimento", pagamento bolletta confermato.
- [ ] 4.3 Test di isolamento in `Importazioni/IsolamentoImportazioniTests.cs`: non membro → 404; categoria e bolletta di altra abitazione → 400; "Stesso file in due abitazioni".
- [ ] 4.4 Verificare che i log non contengano descrizioni o importi delle righe (test sul logger finto o revisione del codice annotata nella PR).

## 5. Frontend

- [ ] 5.1 Modelli e `movimenti/importazione/importazioni.service.ts` (lettura grezza, anteprima, conferma, profili, regole). Verifica: spec Vitest su URL e body.
- [ ] 5.2 Impostazioni → "Profili di importazione": elenco e modulo con caricamento di un file di esempio, tabella delle prime righe e selettori di colonna evidenziati. Verifica: spec del modulo (cambio colonna → evidenziazione; forme dell'importo esclusive).
- [ ] 5.3 Impostazioni → "Regole di importazione": elenco e modulo. Verifica: spec della pagina.
- [ ] 5.4 Procedura passo 1–2: scelta profilo e file, anteprima con stati, filtro "Da controllare", select categoria, "Ricorda per …", scelta Paga bolletta / Nuovo movimento, riepilogo selezionati. Verifica: spec "Riepilogo prima della conferma", "Solo righe da controllare", righe già importate non selezionabili.
- [ ] 5.5 Passo 3 ed errori: esito con conteggi, errori 400 per riga mostrati sulla riga, toast soglie. Voce "Importa estratto conto" nel menu della scheda Movimenti. Verifica: spec della pagina.

## 6. Verifica integrata

- [ ] 6.1 `e2e/importazione.spec.ts` (backend simulato): procedura completa con un file di esempio. Verifica: `npm run test:e2e` verde.
- [ ] 6.2 `dotnet test backend/Casa.sln`, `npm run lint`, `npm run test:unit` verdi.
- [ ] 6.3 Prova manuale su DEV con gli estratti reali delle proprie banche (conto e carta): creare i profili, importare due mesi sovrapposti, verificare totali e assenza di doppioni. Annotare nella PR i formati provati (senza allegare i file).
- [ ] 6.4 `openspec validate add-import-csv --strict` senza errori.

## Workflow follow-up

- Aggiornare `LEGGIMI-OPENSPEC.md` dopo il merge.
- Archiviare con `/opsx:archive add-import-csv`.
