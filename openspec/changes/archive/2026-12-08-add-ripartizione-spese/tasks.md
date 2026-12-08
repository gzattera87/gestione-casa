# Tasks

Prerequisito consigliato: `modifica-features` archiviata (il modale movimento riusa lo
schema "scelta manuale prevale" della modalità abituale).

## 1. Backend: dominio e calcoli puri

- [x] 1.1 `CalcoloQuote` in `Casa.Domain` (design D3): divisione per pesi con resti maggiori e spareggio per `UtenteId`, personale, personalizzata con verifica della somma. Verifica: test "Divisione in parti" (33,34/33,33/33,33) e test di proprietà (1.000 casi casuali: somma = importo, nessuna quota negativa).
- [x] 1.2 `CalcoloTrasferimenti` greedy (D5). Verifica: test "Due membri", "Tre membri", saldi già a zero → nessun trasferimento, al più n−1 trasferimenti.

## 2. Backend: modello e migration

- [x] 2.1 Colonne `RipartizioneAttiva`/`RipartizioneDal` su `Abitazione`, `PagatoDaUtenteId`/`Divisione` su `Movimento`, entità `QuotaMembro`, `QuotaMovimento`, `Regolamento`, enum `DivisioneSpesa` (D1–D4). Verifica: `dotnet build` verde.
- [x] 2.2 Configurazioni EF: check (data obbligatoria se attiva, divisione NULL per entrate/giroconti, pesi 0–100, importi, da ≠ a), FK composita cascade `QuotaMovimento → Movimento` (chiave alternativa `(AbitazioneId, Id)` su `Movimento` se manca), UNIQUE `(AbitazioneId, UtenteId)` e `(MovimentoId, UtenteId)`.
- [x] 2.3 Migration `AddRipartizioneSpese`, revisione SQL, applicazione locale. Verifica: `dotnet test` verde; test DB: eliminare un movimento elimina le sue quote.

## 3. Backend: impostazioni e movimenti

- [x] 3.1 `Casa.Api/Ripartizione/ImpostazioniEndpoints`: GET per tutti, PUT solo Amministratore, creazione dei pesi a 1 alla prima attivazione. Aggiungere peso 1 all'ingresso di un nuovo membro e togliere la riga all'uscita (`GestioneMembri`, accettazione invito). Verifica: test "Attivazione 50/50", "Quote 60/40", "Modifica da parte di un Membro" (403), "Tutti i pesi a zero" (400), nuovo membro con peso 1.
- [x] 3.2 Servizio `RipartizioneMovimenti.ApplicaAsync(movimento, richiesta)`: proposta del pagatore (D2), regole di inclusione (ripartizione attiva, data, pagatore), calcolo e sostituzione delle quote; usato da `MovimentiEndpoints.Crea/Modifica`, dal pagamento bolletta e (se presenti) da generazione ricorrenze e importazione CSV. Verifica: test "Carta personale", "Conto cointestato", "Pagatore indicato a mano", "Pagatore non membro", "Uscita precedente alla data di inizio", "Bolletta pagata", "Modifica dell'importo".
- [x] 3.3 Campi `pagatoDa`, `divisione`, `quote` in `MovimentoRichiesta`/validatore e in `MovimentoDto`. Verifica: test "Spesa personale", "Divisione personalizzata", "Somma personalizzata errata", "Pesi cambiati dopo"; client che non invia `pagatoDa` → proposta applicata.

## 4. Backend: saldi e regolamenti

- [x] 4.1 `GET /ripartizione/saldi?al=` con 3 query aggregate e trasferimenti suggeriti; `GET /ripartizione/dettaglio`. Verifica: test "Due membri", "Saldi a una data", "Ex membro con saldo aperto", somma dei saldi = 0.
- [x] 4.2 CRUD `/ripartizione/regolamenti` con validazione (persone diverse, membri attuali o passati dell'abitazione). Verifica: test "Pareggio" (totali del mese invariati), "Stessa persona" (400).
- [x] 4.3 Test di isolamento in `Ripartizione/IsolamentoRipartizioneTests.cs`: non membro → 404; "Quota per un membro di un'altra abitazione" (400); "Saldi separati".

## 5. Frontend

- [x] 5.1 Modelli e `ripartizione/ripartizione.service.ts`. Verifica: spec Vitest su URL e body (in particolare `pagatoDa` assente vs `{ utenteId: null }`).
- [x] 5.2 Modale movimento: "Pagato da" con proposta dalla modalità e flag di scelta manuale, "Dividi" con i tre modi, editor personalizzato con residuo e "Dividi il resto in parti uguali"; nascosti se la ripartizione è disattivata o il tipo non è Uscita. Verifica: spec "Proposta del pagatore nel modulo", "Divisione personalizzata nel modulo", "Ripartizione disattivata".
- [x] 5.3 Elenco movimenti: riga "Pagato da Mario · diviso in 2" sulle uscite ripartite. Verifica: spec della pagina.
- [x] 5.4 Pagina `ripartizione/conti.page`: saldi per membro, trasferimenti suggeriti con "Segna come regolato", regolamenti con modale, dettaglio per membro; card in Dashboard e voce nelle Impostazioni abitazione. Verifica: spec "Da trasferimento suggerito".
- [x] 5.5 Impostazioni abitazione → "Ripartizione spese" (solo Amministratore modifica): attivazione, data, pesi con percentuali. Verifica: spec della pagina (Membro vede in sola lettura).

## 6. Verifica integrata

- [x] 6.1 `e2e/ripartizione.spec.ts` (backend simulato): attivazione, uscita con carta di un membro, saldi e regolamento. Verifica: `npm run test:e2e` verde.
- [x] 6.2 `dotnet test backend/Casa.sln`, `npm run lint`, `npm run test:unit` verdi.
- [ ] 6.3 Prova manuale su DEV con due account: un mese di spese incrociate, confronto dei saldi con un calcolo a mano, regolamento e azzeramento.
- [x] 6.4 `openspec validate add-ripartizione-spese --strict` senza errori.

## Workflow follow-up

- Aggiornare `LEGGIMI-OPENSPEC.md` (modello dati) dopo il merge.
- Archiviare con `/opsx:archive add-ripartizione-spese`.
