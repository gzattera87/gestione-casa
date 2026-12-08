# Design

## Context

- `Movimento` ha importo sempre positivo; il segno lo dà il `Tipo`. Entrate e uscite hanno
  categoria; i giroconti hanno modalità di destinazione.
- Il pagamento di una bolletta (`BolletteEndpoints.Paga`) crea nella stessa transazione il
  movimento collegato e, con `modifica-features`, calcola gli avvisi soglia.
- Le banche italiane esportano CSV molto diversi: separatore `;` o `,`, codifica UTF-8 o
  Windows-1252, date `dd/MM/yyyy`, decimali con la virgola, intestazioni su più righe,
  importo unico con segno o due colonne "Addebiti"/"Accrediti".
- Gli importi sono `numeric(12,2)`; descrizione movimento max 200 caratteri.

## Goals / Non-Goals

**Goals:**
- Un formato configurato una volta per banca, poi importazione in pochi tocchi.
- Idempotenza: reimportare lo stesso file (o un file che si sovrappone) non crea doppioni.
- Nessuno stato lato server tra anteprima e conferma.

**Non-Goals:**
- File Excel (.xlsx), OFX/QIF, CBI, CAMT.053, PSD2/open banking.
- Riconoscimento automatico del formato senza profilo.
- Apprendimento automatico delle categorie oltre le regole esplicite.
- Importazione di giroconti tra due conti entrambi importati con abbinamento automatico
  delle due righe (si registra il giroconto da un lato e si salta l'altra riga).

## Decisions

### D1. Tabella `ProfiloImportazione`

| Colonna | Tipo | Vincoli |
|---|---|---|
| `Id` | int | PK, IDENTITY |
| `AbitazioneId` | int | NOT NULL, FK → Abitazione (Cascade) |
| `Nome` | varchar(80) | NOT NULL, UNIQUE `(AbitazioneId, lower(Nome))` |
| `ModalitaPagamentoId` | int | NOT NULL, FK composita → ModalitaPagamento, NoAction |
| `Separatore` | char(1) | NOT NULL, `IN (';', ',', '\t', '|')` |
| `Codifica` | smallint | NOT NULL, enum `CodificaFile` (Utf8 = 1, Windows1252 = 2) |
| `RigheDaSaltare` | smallint | NOT NULL default 0, `0–50` (righe prima dell'intestazione) |
| `HaIntestazione` | boolean | NOT NULL default true |
| `ColonnaData` | smallint | NOT NULL, indice 0-based |
| `FormatoData` | varchar(20) | NOT NULL (es. `dd/MM/yyyy`, `yyyy-MM-dd`, `dd.MM.yy`) |
| `ColonnaDescrizione` | smallint | NOT NULL |
| `ColonnaDescrizione2` | smallint | NULL (concatenata, per banche che spezzano la causale) |
| `ColonnaImporto` | smallint | NULL, importo con segno |
| `ColonnaAddebito` | smallint | NULL |
| `ColonnaAccredito` | smallint | NULL |
| `SeparatoreDecimale` | char(1) | NOT NULL, `IN (',', '.')` |
| `SegnoInvertito` | boolean | NOT NULL default false (carte che esportano le spese come positivi) |
| `Attivo` | boolean | NOT NULL default true |
| `CreatoIl`, `ModificatoIl` | timestamptz | audit |

Check: `ColonnaImporto IS NOT NULL` oppure entrambe `ColonnaAddebito` e
`ColonnaAccredito` valorizzate (esclusivi). Le colonne sono per indice perché alcune banche
hanno intestazioni duplicate o vuote; l'interfaccia le mostra con l'intestazione letta.

### D2. Tabella `RegolaImportazione`

| Colonna | Tipo | Vincoli |
|---|---|---|
| `Id` | int | PK, IDENTITY |
| `AbitazioneId` | int | NOT NULL, FK → Abitazione (Cascade) |
| `Testo` | varchar(80) | NOT NULL, confronto "contiene" senza maiuscole/accenti |
| `ApplicaA` | smallint | NOT NULL, enum (Uscite = 1, Entrate = 2, Tutte = 3) |
| `CategoriaId` | int | NULL, FK composita → Categoria, NoAction |
| `ModalitaDestinazioneId` | int | NULL, FK composita → ModalitaPagamento, NoAction (la riga diventa giroconto) |
| `DescrizioneProposta` | varchar(200) | NULL (es. "Spesa Esselunga" invece della causale bancaria) |
| `Priorita` | smallint | NOT NULL default 0 |
| `CreatoIl`, `ModificatoIl` | timestamptz | audit |

Check: esattamente uno tra `CategoriaId` e `ModalitaDestinazioneId`. UNIQUE
`(AbitazioneId, lower(Testo), ApplicaA)`. Le regole sono dell'abitazione (non del profilo):
"ESSELUNGA" vale per conto e carta. Ordine di applicazione: `Priorita` decrescente, poi
testo più lungo (più specifico). Le regole contano come uso delle anagrafiche
(`IUsoAnagrafiche`).

### D3. Idempotenza: `Movimento.RiferimentoImportazione`

Colonna `varchar(64) NULL` + indice UNIQUE `(AbitazioneId, RiferimentoImportazione)`
filtrato sui non NULL. Valore = SHA-256 esadecimale di
`modalitaId | data ISO | importo con segno (invariant) | descrizione originale normalizzata
(trim, spazi singoli, maiuscole) | n`, dove `n` è l'indice dell'occorrenza della stessa
quaterna nel file (due caffè identici lo stesso giorno restano due righe). Calcolato
sempre dal server, dai dati originali della riga e non da quelli modificati dall'utente.
Un file che si sovrappone al precedente (estratti conto mensili con giorni in comune)
produce gli stessi riferimenti → righe marcate "già importata".

### D4. Anteprima (stateless)

`POST /importazioni/anteprima` (multipart: `file`, `profiloId`):
1. Limiti: ≤ 2 MB, ≤ 2.000 righe dati; codifica dal profilo (Windows-1252 tramite
   `CodePagesEncodingProvider`); BOM UTF-8 ignorato.
2. Parsing con `CsvHelper` (`Delimiter`, `BadDataFound` raccolto come errore di riga).
   Righe vuote o con data non leggibile → `stato: "Scartata"` con motivo (es. righe di
   saldo a fine file).
3. Importo: parsing con il separatore decimale del profilo, gestione di `-`, `+`, punti
   delle migliaia; zero → scartata. Segno negativo (o colonna Addebito) = Uscita, positivo
   = Entrata; `SegnoInvertito` lo ribalta.
4. Per ogni riga: `riferimento` (D3); proposta da regole (categoria/giroconto e
   descrizione); stato:
   - `GiaImportata` se il riferimento esiste;
   - `PossibileDuplicato` se esiste un movimento della stessa modalità, stesso tipo e
     importo, data entro ±3 giorni, senza riferimento di importazione (inserito a mano o
     da ricorrenza o da bolletta), non già "consumato" da un'altra riga dello stesso file;
   - `Bolletta` se è un'uscita e c'è una bolletta non pagata con importo uguale e scadenza
     entro −20/+10 giorni dalla data della riga (la più vicina);
   - `Nuova` altrimenti.
5. Risposta: intestazioni lette, righe con indice, dati originali, proposta e stato.

Nulla viene salvato. La categoria proposta deve essere attiva e del tipo giusto,
altrimenti nessuna proposta.

### D5. Conferma

`POST /importazioni/conferma`:
```
{ profiloId, righe: [ { indice, data, importoConSegno, descrizioneOriginale, n,
                         azione: "Movimento" | "PagaBolletta",
                         tipo?, categoriaId?, modalitaDestinazioneId?, descrizione?,
                         bollettaId? } ],
  regoleDaCreare?: [ { testo, applicaA, categoriaId?, modalitaDestinazioneId? } ] }
```
- Il server ricalcola il riferimento da `profilo.ModalitaPagamentoId`, `data`,
  `importoConSegno`, `descrizioneOriginale`, `n`; valida ogni riga con le regole del
  movimento (riusate da `MovimentoRichiestaValidator`) o del pagamento bolletta.
- Tutto in una transazione: se una riga non è valida → 400 con l'elenco delle righe e dei
  motivi, niente salvato. Righe con riferimento già esistente (importate nel frattempo da
  un altro membro) vengono **saltate** e contate, non sono un errore.
- `PagaBolletta` usa il servizio di pagamento estratto da `BolletteEndpoints`
  (`IPagamentoBollette`), con la modalità del profilo e la data della riga; il movimento
  creato riceve il riferimento di importazione.
- `CreatoDaUtenteId` = utente che importa. Descrizione = quella scelta (default: proposta
  dalla regola o descrizione originale troncata a 200).
- Risposta: `{ creati, bollettePagate, saltateGiaImportate, regoleCreate }`. Gli avvisi
  soglia non si calcolano per riga (sarebbero decine di toast): si restituisce solo
  l'elenco delle soglie raggiunte al termine, una volta per soglia.

### D6. Profili: anteprima grezza

`POST /importazioni/lettura-grezza` (multipart: `file`, `separatore?`, `codifica?`,
`righeDaSaltare?`) restituisce le prime 15 righe divise in colonne, con separatore e
codifica indovinati se non indicati (separatore più frequente e coerente tra le righe;
UTF-8 valido altrimenti Windows-1252). Serve solo al modulo del profilo per scegliere le
colonne vedendo i dati veri.

### D7. Endpoint (prefisso `/api/v1/abitazioni/{abitazioneId}`)

| Metodo | Path | Request | Response |
|---|---|---|---|
| GET/POST | `/profili-importazione` | – / `ProfiloRichiesta` | 200 `ProfiloDto[]` / 201 |
| GET/PUT/DELETE | `/profili-importazione/{id}` | – / `ProfiloRichiesta` / – | 200 / 200 / 204 |
| GET/POST | `/regole-importazione` | – / `RegolaRichiesta` | 200 / 201 |
| PUT/DELETE | `/regole-importazione/{id}` | `RegolaRichiesta` / – | 200 / 204 |
| POST | `/importazioni/lettura-grezza` | multipart | 200 `LetturaGrezzaDto` |
| POST | `/importazioni/anteprima` | multipart | 200 `AnteprimaDto` |
| POST | `/importazioni/conferma` | JSON (D5) | 200 `EsitoImportazioneDto`; 400 con errori per riga |

Il profilo eliminato non tocca i movimenti già importati (non c'è FK dal movimento al
profilo).

### D8. Frontend

- Scheda Movimenti → menu "Importa estratto conto" → `movimenti/importazione/` procedura in
  3 passi (pagina a schermo intero):
  1. scelta del profilo (o "Nuovo profilo") e del file;
  2. anteprima: elenco per data con checkbox, tipo e importo, categoria (select), badge di
     stato ("Già importata" disabilitata, "Possibile duplicato" deselezionata, "Bolletta
     Luce casa" con scelta "Paga bolletta / Nuovo movimento", "Scartata" con motivo);
     filtri "Solo da controllare"; cambio categoria → proposta "Ricorda per ESSELUNGA"
     (testo modificabile); riepilogo in basso "23 da importare · uscite 1.240,50 €";
  3. esito con i conteggi e link al mese.
- Impostazioni → "Profili di importazione" (modulo con lettura grezza e selettori di
  colonna che evidenziano la colonna scelta nella tabella di esempio) e "Regole di
  importazione".

## Risks / Trade-offs

- [Formati bancari imprevisti] → profilo configurabile + lettura grezza; i file di esempio
  nei test coprono i casi più comuni (`;` + virgola decimale, `,` + punto, addebiti/
  accrediti separati, Windows-1252 con accenti, righe di saldo finali).
- [Falsi positivi sui duplicati] → solo segnalati e deselezionati, l'utente decide.
- [Doppio conteggio con bollette già pagate a mano] → il movimento di pagamento esiste,
  quindi la riga risulta "Possibile duplicato".
- [Dati bancari sensibili] → il file non viene salvato da nessuna parte; nei log non si
  scrivono descrizioni o importi.
- [Anteprima e conferma non atomiche tra loro] → la conferma rivalida tutto e salta le
  righe importate nel frattempo.

## Migration Plan

1. Migration `AddImportazioneCsv`: tabelle `ProfiloImportazione`, `RegolaImportazione`,
   colonna e indice su `Movimento`. Additiva.
2. Deploy backend, poi PWA.
3. Rollback: revisione precedente; `Down` elimina tabelle e colonna (i movimenti importati
   restano, perdono solo il riferimento e quindi la protezione dai doppioni).
