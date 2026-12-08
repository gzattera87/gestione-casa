# Design

## Context

- Le anagrafiche (`Categoria`, `ModalitaPagamento`, `Utenza`) seguono tutte lo stesso schema:
  entità `Entita, IDiAbitazione` con filtro globale sull'abitazione, FK composite
  `(AbitazioneId, XId)` → `(AbitazioneId, Id)` con `NO ACTION`, `Attiva`, endpoint in
  `Casa.Api/Anagrafiche` con FluentValidation e `IUsoAnagrafiche` per decidere tra cancellazione
  e disattivazione. La modalità abituale della categoria (`Categoria.ModalitaPagamentoId`) è il
  precedente diretto del fornitore abituale.
- `Utenza.Fornitore` è oggi `varchar(80)` libero; solo `UtenzeEndpoints` e il modulo utenza lo usano.
- `GeneratoreRicorrenze` genera per ricorrenza in una transazione con `FOR UPDATE SKIP LOCKED`;
  l'indice UNIQUE `(MovimentoRicorrenteId, DataOccorrenza)` su `Movimento` è la garanzia finale
  contro i doppioni. Il movimento generato passa da `RipartizioneMovimenti.ApplicaAsync`.
- `BolletteEndpoints.Paga` costruisce il movimento del pagamento con `AllineaMovimento` (categoria
  di sistema, importo assoluto, descrizione "Bolletta <utenza> <periodo>").
- Frontend: servizi anagrafiche con `CacheDatiService` (cache offline), `MovimentoModaleComponent`
  con la logica "modalità proposta dalla categoria salvo scelta manuale", coda offline
  `CodaMovimentiService` che invia `MovimentoRichiesta`.

## Goals / Non-Goals

**Goals:**
- Un'unica anagrafica fornitori riusata da categorie, movimenti, ricorrenze e utenze.
- Ricorrenze collegate a un'utenza che producono bollette con la stessa idempotenza dei movimenti.
- Migrazione senza perdita dei fornitori testuali delle utenze.

**Non-Goals:**
- Statistiche/dashboard per fornitore (il filtro sui movimenti basta per ora).
- Creazione rapida di un fornitore dall'interno dei moduli movimento/utenza (si crea dalla
  pagina Fornitori; eventualmente in una change successiva).
- Campi aggiuntivi del fornitore (P.IVA, indirizzo, contatti, icona).
- Bollette a credito generate da ricorrenze (le ricorrenze collegate sono solo uscite).
- Mappatura del fornitore nell'import CSV (`add-import-csv`).

## Decisions

### D1. Tabella `Fornitore`

| Colonna | Tipo | Vincoli |
|---|---|---|
| `Id` | int | PK, IDENTITY |
| `AbitazioneId` | int | NOT NULL, FK `Abitazione` ON DELETE CASCADE |
| `Nome` | varchar(80) | NOT NULL |
| `Note` | varchar(500) | NULL |
| `Attiva` | boolean | NOT NULL, default true |
| `CreatoIl`, `ModificatoIl` | timestamptz | audit (`ConfiguraEntita`) |

Indici: alternate key `(AbitazioneId, Id)` (destinazione delle FK composite); UNIQUE
`(AbitazioneId, lower("Nome"))` per il nome senza distinzione maiuscole/minuscole (stesso
approccio delle altre anagrafiche: il controllo applicativo restituisce 409, l'indice copre la
concorrenza). Il nome è salvato con `Trim()`.

*Alternativa*: riusare `Utenza` o un "tipo" su `Categoria` — scartata, il fornitore è un'entità
indipendente (un supermercato non è un'utenza, e lo stesso gestore può avere più utenze).

### D2. Colonne `FornitoreId`

| Tabella | Colonna | Vincoli |
|---|---|---|
| `Categoria` | `FornitoreId int NULL` | FK composita `(AbitazioneId, FornitoreId)` → `Fornitore`, NO ACTION |
| `Movimento` | `FornitoreId int NULL` | FK composita, NO ACTION; CHECK `"Tipo" <> 3 OR "FornitoreId" IS NULL` |
| `MovimentoRicorrente` | `FornitoreId int NULL` | FK composita, NO ACTION; CHECK come sopra |
| `Utenza` | `FornitoreId int NULL` | FK composita, NO ACTION |

Indice `(AbitazioneId, FornitoreId, Data)` su `Movimento` per il filtro e per coprire la FK; sulle
altre tabelle l'indice della FK composita creato da EF basta.

Validazione comune in `VerificheFornitore` (sul modello di `VerificheModalita`): esistenza
nell'abitazione (filtro globale → altrimenti 400 `fornitoreId`), attivo oppure uguale al valore già
salvato (modifica), assente sui giroconti.

`IUsoAnagrafiche.FornitoreUsatoAsync`: usato se referenziato da `Movimento`,
`MovimentoRicorrente`, `Categoria` o `Utenza`. `UtenzaUsataAsync` (nuovo, o inline in
`UtenzeEndpoints.Elimina`): bollette **o** ricorrenze collegate.

### D3. Endpoint fornitori

Gruppo `/api/v1/abitazioni/{abitazioneId}/fornitori` con `MembroAbitazioneFilter`:

| Metodo | Path | Request | Response |
|---|---|---|---|
| GET | `/` | query `attive?: bool` (default solo attivi) | `200 FornitoreDto[]` ordinati per nome |
| GET | `/{id}` | — | `200 FornitoreDto` / 404 |
| POST | `/` | `FornitoreRichiesta { nome, note? }` | `201 FornitoreDto` / 400 / 409 |
| PUT | `/{id}` | `FornitoreRichiesta { nome, note?, attiva? }` | `200 FornitoreDto` / 400 / 404 / 409 |
| DELETE | `/{id}` | — | `204` se cancellato, `200 FornitoreDto` (attiva=false) se usato |

`FornitoreDto { id, nome, note, attiva }`. La riattivazione passa da `PUT` con `attiva: true`
(stesso pattern di categorie e modalità).

### D4. Estensioni delle API esistenti

| Risorsa | Request (nuovi campi) | Response (nuovi campi) |
|---|---|---|
| Categorie | `fornitoreId?` | `fornitoreId`, `fornitoreNome` |
| Movimenti | `fornitoreId?` | `fornitoreId`, `fornitoreNome`; `GET` mese con query `fornitoreId?` |
| Ricorrenze | `fornitoreId?`, `utenzaId?` | `fornitoreId`, `fornitoreNome`, `utenzaId`, `utenzaNome` |
| Generazione ricorrenze | — | `EsitoGenerazione { movimentiCreati, bolletteCreate, ricorrenze[] }`, `EsitoRicorrenza.bolletteCreate` |
| Utenze | **BREAKING**: `fornitore` (string) → `fornitoreId?`; `pagamentoAutomatico` (bool, default false) | `fornitoreId`, `fornitoreNome`, `pagamentoAutomatico` (il campo `fornitore` testuale sparisce) |
| Bollette | — | `movimentoRicorrenteId`, `movimentoRicorrenteNome` |

L'unico client è la PWA, aggiornata nello stesso rilascio: la rottura del campo `fornitore` delle
utenze è accettabile senza versione di API. La cache offline di una PWA non aggiornata contiene
ancora `fornitore` testuale: il modulo utenza non è usabile offline, quindi nessun invio errato.

### D5. Ricorrenza collegata a un'utenza

Colonna `MovimentoRicorrente.UtenzaId int NULL`, FK composita `(AbitazioneId, UtenzaId)` →
`Utenza`, NO ACTION. CHECK:
`"UtenzaId" IS NULL OR ("Tipo" = 2 AND "CategoriaId" IS NULL AND "FornitoreId" IS NULL)`.

Oggi `CategoriaId` della ricorrenza è obbligatorio per entrate/uscite (validator e
`CK_MovimentoRicorrente_Coerenza`): la regola diventa "obbligatoria se Entrata/Uscita **e**
`UtenzaId` nullo". Il CHECK diventa:
`("Tipo" IN (1, 2) AND ("CategoriaId" IS NOT NULL OR ("Tipo" = 2 AND "UtenzaId" IS NOT NULL)) AND "ModalitaDestinazioneId" IS NULL) OR ("Tipo" = 3 AND ...)` (ramo giroconto invariato). Il
validator rifiuta con 400 categoria/fornitore indicati insieme all'utenza (scelta esplicita invece
di ignorarli in silenzio: un client che li invia ha un'idea sbagliata di cosa verrà registrato).

### D6. Bolletta generata

Colonne su `Bolletta`:

| Colonna | Tipo | Vincoli |
|---|---|---|
| `MovimentoRicorrenteId` | int NULL | FK composita `(AbitazioneId, MovimentoRicorrenteId)` → `MovimentoRicorrente`, NO ACTION |
| `DataOccorrenza` | date NULL | CHECK `("MovimentoRicorrenteId" IS NULL) = ("DataOccorrenza" IS NULL)` |

Indice UNIQUE `(MovimentoRicorrenteId, DataOccorrenza)` filtrato sui non NULL, come su `Movimento`.

`MovimentoRicorrente` riceve un metodo di dominio `GeneraBollettaProssima(Utenza, int categoriaId)`
gemello di `GeneraProssima()`, che avanza indice/contatori allo stesso modo (le bollette contano
come occorrenze generate, per le rate a numero di occorrenze) e restituisce la `Bolletta`:
- `PeriodoDal` = data occorrenza; `PeriodoAl` = `Occorrenza(indice + 1) - 1 giorno`, calcolata
  dalla regola pura (senza limiti di fine o numero di occorrenze, così anche l'ultima rata copre
  il suo periodo), poi limitata a `DataFine` se presente: `min(Occorrenza(indice + 1) - 1, DataFine)`.
- `DataScadenza` = data occorrenza; `Importo` = importo ricorrenza; `CreatoDaUtenteId` = creatore.
- se `Utenza.PagamentoAutomatico`: crea anche il `Movimento` di pagamento (stessi campi di
  `BolletteEndpoints.Paga`: categoria di sistema "Utenze", descrizione della bolletta,
  `FornitoreId` dell'utenza, modalità della ricorrenza, data = occorrenza) con
  `MovimentoRicorrenteId`/`DataOccorrenza` valorizzati, e imposta `DataPagamento` e `Movimento`
  della bolletta.

Per evitare due copie della costruzione del movimento di pagamento, la logica di
`AllineaMovimento` + descrizione passa in un helper condiviso in `Casa.Infrastructure/Bollette`
(o metodo statico su `Bolletta`), usato sia da `Paga` sia dal generatore.

*Alternativa*: generare il movimento e poi "agganciare" una bolletta — scartata: per le utenze
senza pagamento automatico non deve esistere alcun movimento finché non si paga.

### D7. Generatore

In `GeneraRicorrenzaAsync`:
- `giaRegistrate` = date da `Movimenti` **∪** date da `Bollette` per la ricorrenza;
- se `ricorrenza.UtenzaId` è valorizzato carica l'utenza (anche disattivata) e la categoria di
  sistema "Utenze" una volta per ricorrenza; ramo bolletta invece di `GeneraProssima()`; il
  movimento di pagamento automatico passa da `ripartizione.ApplicaAsync` come gli altri generati;
- inserimento in ordine: movimento, `SaveChanges`, poi bolletta con `MovimentoId` (come in `Paga`),
  tutto nella transazione della ricorrenza; la violazione UNIQUE di uno dei due indici porta al
  rollback già gestito;
- `AvvisiAsync` aggiunge: fornitore disattivato, utenza disattivata, categoria di sistema
  mancante (in quel caso la ricorrenza viene saltata con avviso, senza avanzare).
- `EsitoRicorrenza` aggiunge `BolletteCreate`; `MassimoPerChiamata` conta movimenti + bollette.

`RicorrenzeEndpoints.Elimina`: "usata" = ha movimenti **o** bollette.

### D8. Frontend

- `core/modelli.ts`: `Fornitore`, campi nuovi su `Categoria`, `Movimento`, `MovimentoRichiesta`,
  `Ricorrenza`, `Utenza`, `Bolletta`, `EsitoGenerazione`.
- `anagrafiche/fornitori.service.ts` (con `CacheDatiService`, chiave `"<abitazioneId>:fornitori"`),
  `fornitori.page.*`, `fornitore-modale.component.*`; rotta `impostazioni/fornitori` e voce in
  Impostazioni.
- Modale categoria: select "Fornitore abituale" (attivi + quello già associato).
- Modale movimento: select fornitore nascosta per i giroconti; segnale `fornitoreToccato`
  speculare a quello della modalità; in modifica nessuna proposta. Elenco: "Categoria · Fornitore".
  Filtri: select fornitore. La coda offline salva `fornitoreId` nella richiesta (nessun cambio di
  struttura: serializza già la `MovimentoRichiesta`).
- Modale ricorrenza: select "Collega a utenza" (solo per Uscita); se valorizzata nasconde categoria
  e fornitore e mostra la nota "bollette registrate già pagate / da pagare" dal flag dell'utenza.
- Modale utenza: select fornitore al posto del testo; toggle "Pagamento automatico".
- Bollette: icona ripetizione + "Da ricorrenza: <nome>"; la pagina Bollette chiama la generazione
  una volta per abitazione nella sessione, condividendo con Movimenti lo stato "già generato"
  (spostare il flag da `MovimentiPage` a un servizio, es. `RicorrenzeService.generaSeNecessario()`).
- Messaggio: solo movimenti → testo attuale; con bollette → "Registrati da ricorrenze: N
  movimenti, M bollette" (singolari corretti).

## Risks / Trade-offs

- [Rottura del campo `fornitore` delle utenze] → frontend e backend nello stesso rilascio; test API
  aggiornati; nessun altro client.
- [Migrazione dati dei fornitori testuali con varianti di maiuscole/spazi] → raggruppamento per
  `lower(trim())` con il nome della prima occorrenza (per `Id` utenza); test sulla migrazione con
  Testcontainers.
- [Un'occorrenza dovuta con categoria di sistema "Utenze" mancante] → la ricorrenza non avanza e
  l'esito riporta l'avviso, invece di registrare dati incoerenti.
- [Pagamento automatico che "paga" bollette il cui importo reale è diverso] → la bolletta resta
  modificabile e l'importo si propaga al movimento collegato (regola già esistente).
- [Più complessità nel generatore] → metodo di dominio testato a unità (`CalendarioRicorrenza` /
  `MovimentoRicorrente`), test di concorrenza esistenti estesi alle bollette.

## Migration Plan

Una migrazione EF `AddFornitori`:
1. crea `Fornitore` con indici;
2. aggiunge le colonne `FornitoreId` (Categoria, Movimento, MovimentoRicorrente, Utenza),
   `Utenza.PagamentoAutomatico` (default false), `MovimentoRicorrente.UtenzaId`,
   `Bolletta.MovimentoRicorrenteId`/`DataOccorrenza`, CHECK e indici;
3. SQL dati: `INSERT INTO "Fornitore" ("AbitazioneId","Nome","Attiva","CreatoIl","ModificatoIl")
   SELECT DISTINCT ON ("AbitazioneId", lower(trim("Fornitore"))) ...` dalle utenze con fornitore
   non vuoto, poi `UPDATE "Utenza" SET "FornitoreId" = ...` per corrispondenza `lower(trim())`;
4. elimina `Utenza.Fornitore`.

Rollback: il `Down` ricrea `Utenza.Fornitore` popolandolo dal nome del fornitore collegato prima
di eliminare le colonne e la tabella, così un ritorno alla versione precedente non perde i dati.
Deploy: migrazione applicata all'avvio come per le change precedenti, poi frontend.
