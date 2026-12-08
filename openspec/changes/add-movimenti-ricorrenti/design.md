# Design

## Context

- `Movimento` (Id, AbitazioneId, Tipo, Data, Importo, CategoriaId?, ModalitaPagamentoId,
  ModalitaDestinazioneId?, CreatoDaUtenteId, Descrizione) ha FK composite
  `(AbitazioneId, XId)` verso le anagrafiche, il vincolo `CK_Movimento_Coerenza` e un
  collegamento uno a uno opzionale con `Bolletta`.
- La validazione di un movimento (categoria dello stesso tipo, anagrafiche attive e della
  stessa abitazione) è in `MovimentiEndpoints` + `MovimentoRichiestaValidator`.
- `modifica-features` aggiunge gli avvisi soglia calcolati dopo il salvataggio di
  un'uscita (`IAvvisiSoglia`).
- Cloud Run ha `min-instances=0` e non esiste ancora un job pianificato.
- `IUsoAnagrafiche` decide se un'anagrafica è "usata" (disattivazione invece di
  cancellazione).

## Goals / Non-Goals

**Goals:**
- Registrare in automatico, una volta sola, le occorrenze dovute fino a oggi.
- Riutilizzare le regole di validazione dei movimenti esistenti.
- Calcolo delle date deterministico, in una funzione pura facilmente testabile.

**Non-Goals:**
- Importi variabili da confermare a ogni occorrenza (es. bollette): restano gestiti da
  Utenze/Bollette.
- Proiezioni delle spese future in Dashboard (possibile change successiva).
- Regole complesse (ultimo venerdì del mese, giorni lavorativi, festività).
- Notifiche sulle ricorrenze (eventuale estensione di `add-promemoria-scadenze`).

## Decisions

### D1. Tabella `MovimentoRicorrente`

| Colonna | Tipo | Vincoli |
|---|---|---|
| `Id` | int | PK, IDENTITY |
| `AbitazioneId` | int | NOT NULL, FK → Abitazione (Cascade) |
| `Nome` | varchar(80) | NOT NULL; UNIQUE `(AbitazioneId, lower(Nome))` |
| `Tipo` | smallint | NOT NULL, `TipoMovimento` (1, 2, 3) |
| `Importo` | numeric(12,2) | NOT NULL, `> 0` |
| `CategoriaId` | int | NULL, FK composita `(AbitazioneId, CategoriaId)` → Categoria, NoAction |
| `ModalitaPagamentoId` | int | NOT NULL, FK composita → ModalitaPagamento, NoAction |
| `ModalitaDestinazioneId` | int | NULL, FK composita → ModalitaPagamento, NoAction |
| `Descrizione` | varchar(200) | NULL (copiata nei movimenti generati) |
| `Frequenza` | smallint | NOT NULL, enum `FrequenzaRicorrenza` (Settimanale = 1, Mensile = 2, Annuale = 3) |
| `Intervallo` | smallint | NOT NULL, `BETWEEN 1 AND 52` (ogni N settimane/mesi/anni) |
| `DataInizio` | date | NOT NULL, prima occorrenza; il giorno del mese fa da "giorno di riferimento" |
| `DataFine` | date | NULL, `>= DataInizio` |
| `NumeroOccorrenze` | smallint | NULL, `BETWEEN 1 AND 600`; esclusivo con `DataFine` (check) |
| `OccorrenzeGenerate` | smallint | NOT NULL default 0 (conteggio per `NumeroOccorrenze`) |
| `ProssimaData` | date | NULL; NULL = ricorrenza conclusa |
| `Attiva` | boolean | NOT NULL default true (false = sospesa o disattivata) |
| `CreatoDaUtenteId` | int | NOT NULL, FK → Utente, NoAction |
| `CreatoIl`, `ModificatoIl` | timestamptz | audit standard |

Check `CK_MovimentoRicorrente_Coerenza` uguale a quello di `Movimento` (entrate/uscite con
categoria, giroconti con destinazione diversa dall'origine). Indice
`(AbitazioneId, Attiva, ProssimaData)` per la generazione. Chiave alternativa
`(AbitazioneId, Id)` per la FK composita da `Movimento`.

`MovimentoRicorrente : Entita, IDiAbitazione` → filtro globale per abitazione.

### D2. Colonne nuove su `Movimento`

| Colonna | Tipo | Vincoli |
|---|---|---|
| `MovimentoRicorrenteId` | int | NULL, FK composita `(AbitazioneId, MovimentoRicorrenteId)` → MovimentoRicorrente, NoAction |
| `DataOccorrenza` | date | NULL; check: entrambe NULL o entrambe valorizzate |

Indice UNIQUE `(MovimentoRicorrenteId, DataOccorrenza)` `WHERE MovimentoRicorrenteId IS NOT NULL`:
è la garanzia di idempotenza anche con richieste concorrenti. `DataOccorrenza` conserva la
data prevista anche se l'utente poi cambia la `Data` del movimento.

### D3. Calendario come funzione pura in `Casa.Domain`

`CalendarioRicorrenza.Occorrenza(DataOnly inizio, Frequenza f, int intervallo, int n)`
restituisce l'n-esima data (n = 0 è `DataInizio`):
- Settimanale: `inizio + 7·intervallo·n` giorni.
- Mensile: mese `inizio + intervallo·n`, giorno `min(giornoDi(inizio), giorniNelMese)`.
- Annuale: anno `inizio + intervallo·n`, stesso giorno e mese; il 29/02 diventa 28/02 negli
  anni non bisestili.

Si calcola sempre da `DataInizio` e non dall'occorrenza precedente, così un 31 accorciato a
30 torna 31 il mese dopo (niente deriva). `ProssimaData` è una cache dell'occorrenza
`OccorrenzeGenerate + saltate`; per semplicità si memorizza anche `IndiceProssima smallint`
(indice n della prossima occorrenza), aggiornato insieme a `ProssimaData`.

### D4. Generazione idempotente, su richiesta del client

Servizio `IGeneratoreRicorrenze.GeneraAsync(int abitazioneId, DateOnly oggi, ct)`:
1. Carica le ricorrenze attive con `ProssimaData <= oggi` (`FOR UPDATE SKIP LOCKED`
   tramite `FromSql`, per evitare che due richieste lavorino la stessa ricorrenza).
2. Per ognuna, finché `ProssimaData <= oggi` e la ricorrenza non è conclusa (max 400
   occorrenze per chiamata): crea il movimento con `Data = DataOccorrenza = ProssimaData`,
   `CreatoDaUtenteId` = creatore della ricorrenza; avanza indice, `ProssimaData` e
   `OccorrenzeGenerate`; se supera `DataFine` o `NumeroOccorrenze` imposta
   `ProssimaData = NULL`.
3. Salva in un'unica transazione per ricorrenza. Una violazione dell'indice UNIQUE (D2)
   viene trattata come "già generata": si ricarica e si prosegue.

Se categoria o modalità della ricorrenza sono state disattivate, la generazione **non** si
blocca (la ricorrenza è un accordo già preso: l'affitto si paga lo stesso) ma il risultato
riporta un avviso per quella ricorrenza. Gli avvisi soglia di `modifica-features` non si
calcolano nella generazione (sarebbero toast multipli all'apertura).

`oggi` = data corrente in `Europe/Rome` da `TimeProvider` (helper comune
`Calendario.OggiItalia(TimeProvider)`, se non esiste già lo si crea qui).

*Alternative*: job pianificato su Cloud Scheduler (rimandato ad `add-promemoria-scadenze`,
che potrà chiamare lo stesso servizio per tutte le abitazioni); generazione dentro le GET
dei movimenti (scartata: effetti collaterali in una lettura); occorrenze "virtuali"
calcolate al volo senza registrarle (scartata: saldi, dashboard e filtri lavorano sui
movimenti reali).

### D5. Modifica, salto, sospensione, eliminazione

- **Modifica** (PUT): cambia il modello per le occorrenze future. Se cambiano `DataInizio`,
  `Frequenza` o `Intervallo`, l'indice riparte: `DataInizio` deve essere > dell'ultima
  `DataOccorrenza` generata (altrimenti 400), `IndiceProssima = 0`. I movimenti già
  generati non cambiano.
- **Salta** (`POST /{id}/salta`): avanza la prossima occorrenza senza creare movimenti.
  Non conta ai fini di `NumeroOccorrenze` (una rata saltata resta da pagare e si aggiunge
  in coda), mentre `DataFine` resta un limite fisso.
- **Sospendi/Riattiva**: `Attiva = false/true`. Alla riattivazione, se `ProssimaData` è
  nel passato, il client riceve l'elenco delle occorrenze arretrate e sceglie
  "Registra arretrati" (genera) o "Riparti da oggi" (salta fino alla prima data ≥ oggi).
- **Eliminazione**: se ha generato movimenti → disattivata (convenzione delle
  anagrafiche), altrimenti cancellata. I movimenti generati restano.
- **Movimento generato**: modificabile ed eliminabile come gli altri; l'eliminazione non
  lo rigenera perché `ProssimaData` è già avanzata.

### D6. Endpoint (prefisso `/api/v1/abitazioni/{abitazioneId}`)

| Metodo | Path | Request | Response |
|---|---|---|---|
| GET | `/ricorrenze?includiInattive=` | – | 200 `RicorrenzaDto[]` |
| GET | `/ricorrenze/{id}` | – | 200 `RicorrenzaDto` |
| POST | `/ricorrenze` | `RicorrenzaRichiesta` | 201 `RicorrenzaDto` |
| PUT | `/ricorrenze/{id}` | `RicorrenzaRichiesta` | 200 `RicorrenzaDto` |
| DELETE | `/ricorrenze/{id}` | – | 204 (cancellata) / 200 `RicorrenzaDto` (disattivata) |
| POST | `/ricorrenze/{id}/salta` | – | 200 `RicorrenzaDto` |
| POST | `/ricorrenze/{id}/sospendi` | – | 200 `RicorrenzaDto` |
| POST | `/ricorrenze/{id}/riattiva` | `{ arretrati: "Registra" \| "Salta" }` | 200 `RicorrenzaDto` |
| POST | `/ricorrenze/esegui` | – | 200 `EsecuzioneDto` |

```
RicorrenzaRichiesta { nome, tipo, importo, categoriaId?, modalitaPagamentoId,
                      modalitaDestinazioneId?, descrizione?, frequenza, intervallo,
                      dataInizio, dataFine?, numeroOccorrenze? }
RicorrenzaDto       { id, ...campi richiesta, categoriaNome?, modalitaNome,
                      modalitaDestinazioneNome?, attiva, conclusa, prossimaData?,
                      prossimeDate: date[3], occorrenzeGenerate, arretrati: int }
EsecuzioneDto       { movimentiCreati: int, ricorrenze: [{ id, nome, creati, avvisi: string[] }] }
```

`MovimentoDto` riceve `movimentoRicorrenteId?` e `ricorrenzaNome?`.
Validazione con FluentValidation, riusando le regole di `MovimentoRichiestaValidator`
(estratte in un set di regole comune) più: `intervallo` 1–52, `dataFine >= dataInizio`,
`dataFine` e `numeroOccorrenze` mutuamente esclusivi.

### D7. Frontend

- `anagrafiche/ricorrenze.page` (Impostazioni → "Movimenti ricorrenti"): elenco con nome,
  importo, frequenza leggibile ("ogni mese il 5", "ogni 3 mesi", "ogni anno il 15/03"),
  prossima data, stato (attiva, sospesa, conclusa, "rata 7 di 24").
- `ricorrenza-modale.component`: stessi campi del modale movimento + sezione "Ripetizione"
  con anteprima live delle prossime 3 date (calcolata lato client con un port TypeScript
  di D3, `shared/calendario-ricorrenza.ts`, testato con gli stessi casi del backend).
- `MovimentiPage`: al primo caricamento per abitazione nella sessione chiama
  `POST /ricorrenze/esegui`; se `movimentiCreati > 0` ricarica e mostra un toast
  ("Registrati 2 movimenti ricorrenti"); gli avvisi vanno in un toast warning.
- Icona `repeat-outline` sui movimenti con `movimentoRicorrenteId`.

## Risks / Trade-offs

- [Nessuno apre l'app per settimane → movimenti registrati in ritardo] → la data dei
  movimenti è comunque quella prevista; i totali si correggono alla prima apertura.
  Il job di `add-promemoria-scadenze` potrà eliminare il ritardo.
- [Dimenticata una ricorrenza attiva dopo aver disdetto l'abbonamento] → la pagina mostra
  le prossime date; il movimento generato si elimina come gli altri.
- [Concorrenza tra due membri] → `SKIP LOCKED` + indice UNIQUE (D2), coperti da test.
- [Modifiche retroattive] → non supportate di proposito (D5): per correggere il passato
  si modificano i singoli movimenti.

## Migration Plan

1. Migration `AddMovimentiRicorrenti`: tabella `MovimentoRicorrente`, colonne su
   `Movimento`, indici e check. Additiva.
2. Deploy backend, poi PWA. Il vecchio frontend ignora i campi nuovi.
3. Rollback: revisione Cloud Run precedente; `Down` elimina tabella e colonne (si perde il
   collegamento movimento → ricorrenza, i movimenti restano).
