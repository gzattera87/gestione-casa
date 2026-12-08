# Design

## Context

- `Movimento.CreatoDaUtenteId` indica chi ha registrato il movimento, non chi lo ha pagato.
- `ModalitaPagamento.TitolareUtenteId` (opzionale) indica il membro titolare di una carta o
  di un conto; una modalità senza titolare è "della casa" (conto cointestato, contanti
  comuni).
- Ruoli: Amministratore e Membro; un membro rimosso o uscito resta come
  `CreatoDaUtenteId` dei suoi movimenti; la dashboard lo mostra come "ex membro".
- Il pagamento di una bolletta crea un'uscita nella categoria di sistema "Utenze".
- `add-movimenti-ricorrenti` e `add-import-csv` creano movimenti con lo stesso percorso di
  validazione dei movimenti manuali.

## Goals / Non-Goals

**Goals:**
- Saldi esatti al centesimo e stabili nel tempo (le quote non cambiano retroattivamente).
- Zero lavoro in più per chi non usa la ripartizione (disattivata di default).
- Proposta automatica del pagatore che copra il caso più comune.

**Non-Goals:**
- Ripartizione delle entrate (rimborsi, affitti percepiti).
- Valute diverse dall'euro, pagamenti reali tra i membri (PSD2, Satispay...).
- Spese condivise tra abitazioni diverse.
- Ripartizione per categoria (es. "Spesa alimentare 50/50, Svago personale"): possibile
  estensione delle quote predefinite.

## Decisions

### D1. Impostazioni su `Abitazione` e `QuotaMembro`

Colonne su `Abitazione`:

| Colonna | Tipo | Vincoli |
|---|---|---|
| `RipartizioneAttiva` | boolean | NOT NULL default false |
| `RipartizioneDal` | date | NULL; obbligatoria se attiva (check) |

Tabella `QuotaMembro`:

| Colonna | Tipo | Vincoli |
|---|---|---|
| `Id` | int | PK, IDENTITY |
| `AbitazioneId` | int | NOT NULL, FK → Abitazione (Cascade) |
| `UtenteId` | int | NOT NULL, FK → Utente (Cascade) |
| `Peso` | smallint | NOT NULL, `BETWEEN 0 AND 100` |
| `CreatoIl`, `ModificatoIl` | timestamptz | audit |

UNIQUE `(AbitazioneId, UtenteId)`. Per evitare membri senza peso, alla prima attivazione
si crea una riga con peso 1 per ogni membro; un nuovo membro che entra riceve peso 1; un membro che esce perde la riga (le quote già
fissate restano in `QuotaMovimento`). Almeno un peso > 0 (validazione). Le modifiche alle
impostazioni sono riservate all'Amministratore (filtro esistente
`AmministratoreAbitazioneFilter`).

### D2. Pagatore e divisione su `Movimento`

| Colonna | Tipo | Vincoli |
|---|---|---|
| `PagatoDaUtenteId` | int | NULL, FK → Utente, NoAction |
| `Divisione` | smallint | NULL, enum `DivisioneSpesa` (Quote = 1, Personale = 2, Personalizzata = 3) |

Check: `Divisione IS NULL` per entrate e giroconti; per le uscite `Divisione` è NULL quando
la spesa non entra nella ripartizione (ripartizione spenta, data precedente a
`RipartizioneDal`, oppure `PagatoDaUtenteId` NULL = pagata con soldi comuni).

Regola di proposta del pagatore (client e server, quando il campo non è inviato):
titolare della modalità se membro attuale, altrimenti NULL (spesa comune). Se il client
invia esplicitamente `pagatoDaUtenteId`, deve essere un membro attuale (400 altrimenti);
in modifica è ammesso anche il valore già salvato di un ex membro.

### D3. `QuotaMovimento`: quote fissate al salvataggio

| Colonna | Tipo | Vincoli |
|---|---|---|
| `Id` | int | PK, IDENTITY |
| `AbitazioneId` | int | NOT NULL |
| `MovimentoId` | int | NOT NULL, FK composita `(AbitazioneId, MovimentoId)` → Movimento, Cascade |
| `UtenteId` | int | NOT NULL, FK → Utente, NoAction |
| `Importo` | numeric(12,2) | NOT NULL, `>= 0` |
| `CreatoIl`, `ModificatoIl` | timestamptz | audit |

UNIQUE `(MovimentoId, UtenteId)`. Invariante (verificata dal servizio, coperta da test):
somma delle quote = importo del movimento. Calcolo (`CalcoloQuote`, funzione pura in
`Casa.Domain`):
- **Quote**: importo × peso / somma pesi dei membri attuali con peso > 0, arrotondato per
  difetto al centesimo; i centesimi residui vanno uno a uno ai resti maggiori, a parità al
  `UtenteId` minore (deterministico). 100 € su 1/1/1 → 33,34 + 33,33 + 33,33.
- **Personale**: una sola quota, del pagatore, pari all'importo (non genera debiti).
- **Personalizzata**: importi inviati dal client per membri attuali; somma = importo
  (400 altrimenti).

Le quote si ricalcolano a ogni modifica del movimento che cambia importo, pagatore,
divisione o data (con i pesi correnti), si cancellano se la divisione diventa NULL. Un
movimento modificato oggi usa i pesi di oggi: comportamento dichiarato nell'interfaccia
("le quote vengono ricalcolate").

### D4. `Regolamento`

| Colonna | Tipo | Vincoli |
|---|---|---|
| `Id` | int | PK, IDENTITY |
| `AbitazioneId` | int | NOT NULL, FK → Abitazione (Cascade) |
| `DaUtenteId` | int | NOT NULL, FK → Utente, NoAction |
| `AUtenteId` | int | NOT NULL, FK → Utente, NoAction, `<> DaUtenteId` |
| `Importo` | numeric(12,2) | NOT NULL, `> 0` |
| `Data` | date | NOT NULL |
| `Nota` | varchar(200) | NULL |
| `CreatoDaUtenteId` | int | NOT NULL, FK → Utente, NoAction |
| `CreatoIl`, `ModificatoIl` | timestamptz | audit |

Non è un `Movimento`: non tocca saldi delle modalità, totali, dashboard o soglie.
Ammesso verso o da un ex membro (per chiudere i conti dopo l'uscita), purché sia stato
membro (ha quote o pagamenti nell'abitazione).

### D5. Saldi

Per ogni utente coinvolto (pagatore, titolare di quote o di regolamenti):
- `pagato` = Σ importi delle uscite con `Divisione` non NULL e `PagatoDaUtenteId` = utente;
- `dovuto` = Σ sue `QuotaMovimento`;
- `regolatoDato` / `regolatoRicevuto` = Σ regolamenti;
- `saldo` = pagato − dovuto + regolatoDato − regolatoRicevuto (positivo = deve ricevere).

Somma dei saldi = 0 (verificata nei test). Parametro opzionale `al` (data) per vedere i
saldi a una data. **Trasferimenti suggeriti**: algoritmo greedy (il debitore con saldo più
negativo paga il creditore con saldo più positivo, fino a esaurimento), al più n−1
trasferimenti per n persone, importi al centesimo.

Calcolo con 3 query aggregate (pagato, dovuto, regolamenti) raggruppate per utente;
volumi minimi, nessuna tabella di saldi materializzata.

### D6. Endpoint (prefisso `/api/v1/abitazioni/{abitazioneId}`)

| Metodo | Path | Request | Response |
|---|---|---|---|
| GET | `/ripartizione` | – | 200 `{ attiva, dal?, quote: [{ utenteId, nome, peso, percentuale }] }` |
| PUT | `/ripartizione` | `{ attiva, dal?, quote: [{ utenteId, peso }] }` (Amministratore) | 200; 403 per Membro |
| GET | `/ripartizione/saldi?al=` | – | 200 `{ membri: [{ utenteId, nome, exMembro, pagato, dovuto, regolatoDato, regolatoRicevuto, saldo }], trasferimenti: [{ daUtenteId, daNome, aUtenteId, aNome, importo }] }` |
| GET | `/ripartizione/dettaglio?utenteId=&anno=&mese=` | – | 200 uscite con pagatore e quota dell'utente |
| GET/POST | `/ripartizione/regolamenti` | – / `{ daUtenteId, aUtenteId, importo, data, nota? }` | 200 / 201 |
| PUT/DELETE | `/ripartizione/regolamenti/{id}` | … | 200 / 204 |

Movimenti: `MovimentoRichiesta` riceve `pagatoDa?: { utenteId: int | null }`,
`divisione?` e `quote?: [{ utenteId, importo }]`. L'oggetto `pagatoDa` assente significa
"applica la proposta D2", `{ utenteId: null }` significa "spesa comune": così si
distingue "non indicato" da "nessuno" senza tipi `Optional<T>`, restando compatibili con
FluentValidation e con i client che non conoscono il campo. `MovimentoDto` riceve
`pagatoDaUtenteId`, `pagatoDaNome`, `divisione` e `quote[]`. Il pagamento bolletta applica
la proposta D2 con la modalità scelta e la divisione Quote.

### D7. Frontend

- Modale movimento (solo uscite e ripartizione attiva): riga "Pagato da" (select: membri
  attuali + "Soldi comuni"), proposta al cambio di modalità finché l'utente non la tocca
  (stesso schema `modalitaToccata` di `modifica-features`); riga "Dividi" con segmento
  "In parti / Solo mia / Personalizza"; "Personalizza" mostra un importo per membro con
  il residuo da assegnare in tempo reale e pulsante "Dividi il resto in parti uguali".
- Elenco movimenti: sotto le uscite ripartite "Pagato da Mario · diviso in 2".
- Nuova pagina `ripartizione/conti.page` ("Conti tra membri"): card per membro con saldo
  colorato (verde: deve ricevere, rosso: deve dare), trasferimenti suggeriti con pulsante
  "Segna come regolato" che precompila il regolamento, elenco regolamenti, dettaglio per
  membro. Raggiungibile da Dashboard (card "Conti tra membri" se attiva) e da
  Impostazioni → Abitazione.
- Impostazioni → Abitazione → "Ripartizione spese" (Amministratore): attiva, data di
  inizio, pesi con anteprima in percentuale.

## Risks / Trade-offs

- [Pagatore proposto sbagliato (carta del partner usata dall'altro)] → modificabile nel
  modale; la proposta riguarda solo il titolare della modalità.
- [Pesi cambiati e movimenti modificati in seguito] → ricalcolo con i pesi correnti,
  segnalato nel modale; accettato per semplicità.
- [Membro che esce con saldo aperto] → resta nei saldi come ex membro finché il saldo non
  è zero; i regolamenti verso di lui sono ammessi.
- [Arrotondamenti] → funzione pura con test di proprietà (somma = importo per importi e
  pesi casuali).

## Migration Plan

1. Migration `AddRipartizioneSpese`: colonne su `Abitazione` e `Movimento`, tabelle
   `QuotaMembro`, `QuotaMovimento`, `Regolamento`. Nessun backfill: la ripartizione è
   spenta per tutte le abitazioni.
2. Deploy backend, poi PWA. Il vecchio frontend non invia `pagatoDa`: il server applica la
   proposta, quindi le uscite inserite da client vecchi sono ripartite correttamente.
3. Rollback: revisione precedente; `Down` elimina tabelle e colonne (si perdono quote e
   regolamenti).
