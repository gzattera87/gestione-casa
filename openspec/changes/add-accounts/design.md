# Design — add-accounts

## Context

Oggi `ModalitaPagamento` porta tutto: titolare, `SaldoIniziale`/`DataSaldoIniziale` e, solo per
le Carte, `ContoAddebitoId` (FK su un'altra modalità di tipo Conto). Il saldo è calcolato in
`SaldiEndpoints` (`GET /modalita-pagamento/saldi`) con un'unica query aggregata per modalità.
`Movimento`, `Bolletta`, `MovimentoRicorrente`, `Utenza` e `Categoria` referenziano la modalità
con FK composite `(AbitazioneId, ModalitaPagamentoId)` → alternate key `(AbitazioneId, Id)`.
Il pagatore proposto per la ripartizione è calcolato sia nel backend
(`RipartizioneMovimenti.PropostaAsync`) sia nel frontend (`ripartizione/divisione.ts`), in base
a `TitolareUtenteId` della modalità.

Attenzione al nome: in `frontend/src/app/ripartizione/conti.page.*` "conti" significa "conti tra
membri" (ripartizione). La nuova anagrafica vive in `anagrafiche/` con nomi `conto-*`/`conti.*`
in quella cartella, senza toccare la pagina della ripartizione.

## Goals / Non-Goals

**Goals:**
- Nuova entità `Conto` con intestatari multipli, a cui si collegano le modalità.
- Saldo calcolato per conto, sempre al volo, in una sola query.
- Migrazione dati senza perdita per le modalità di tipo Conto.

**Non-Goals:**
- Registrare movimenti direttamente su un conto (i movimenti restano sulle modalità).
- Giroconti "tra conti" come nuovo tipo: si usano i giroconti tra modalità collegate.
- Saldo per modalità non collegate (Contanti, Satispay…): chi lo vuole crea un conto apposito.
- IBAN o altri dati bancari sensibili.
- Saldi dei conti in dashboard (eventuale change futura).

## Decisions

### D1. Modello dati

**Tabella `Conto`** (`Entita`, `IDiAbitazione`, filtro globale per abitazione)

| Colonna | Tipo | Vincoli |
|---|---|---|
| `Id` | int | PK, IDENTITY |
| `AbitazioneId` | int | FK → `Abitazione` ON DELETE CASCADE |
| `Nome` | varchar(60) | NOT NULL; UNIQUE `(AbitazioneId, lower(Nome))` creato in SQL (`IX_Conto_AbitazioneId_lower_Nome`) |
| `Istituto` | varchar(80) | NULL |
| `SaldoIniziale` | numeric(12,2) | NOT NULL DEFAULT 0, può essere negativo |
| `DataSaldoIniziale` | date | NULL |
| `Icona` | varchar(40) | NULL |
| `Ordine` | smallint | NOT NULL DEFAULT 0 |
| `Attivo` | boolean | NOT NULL DEFAULT true |
| `CreatoIl`, `ModificatoIl` | timestamptz | audit |

Alternate key `(AbitazioneId, Id)` come destinazione delle FK composite.

**Tabella `IntestatarioConto`** (`Entita`, `IDiAbitazione`, come `QuotaMovimento`)

| Colonna | Tipo | Vincoli |
|---|---|---|
| `Id` | int | PK, IDENTITY |
| `AbitazioneId` | int | parte della FK composita |
| `ContoId` | int | FK `(AbitazioneId, ContoId)` → `Conto(AbitazioneId, Id)` ON DELETE CASCADE |
| `UtenteId` | int | FK → `Utente` ON DELETE RESTRICT |
| `CreatoIl`, `ModificatoIl` | timestamptz | audit |

UNIQUE `(ContoId, UtenteId)`; indice su `UtenteId`.

**`ModalitaPagamento`**: aggiunta `ContoId int NULL`, FK composita `(AbitazioneId, ContoId)` →
`Conto(AbitazioneId, Id)` ON DELETE RESTRICT (un conto con modalità non si cancella, si disattiva),
indice `(AbitazioneId, ContoId)`. Rimosse `ContoAddebitoId`, `SaldoIniziale`, `DataSaldoIniziale`
con relativa FK e indice.

*Perché una tabella di intestatari e non un flag "condiviso" + titolare*: scelta dell'utente;
copre personale, cointestato e comune con un solo concetto. *Perché FK composita anche per
`IntestatarioConto`*: è la convenzione del progetto per garantire che il figlio sia della stessa
abitazione del padre (vedi `QuotaMovimento`, `Movimento`).

*Alternativa scartata*: tenere `TipoModalita.Conto` come "il conto" e aggiungere intestatari alla
modalità. Mescola strumento (con cosa pago) e contenitore del saldo (dove sono i soldi): è
proprio il limite di oggi.

`TipoModalita.Conto` resta (significa "bonifico/addebito diretto dal conto"): nessun cambio di enum.

### D2. Calcolo del saldo

`GET /conti/saldi` in un'unica query aggregata, sul modello dell'attuale `SaldiEndpoints`:

```
saldo(c) = c.SaldoIniziale + Σ movimenti mv con data ≥ c.DataSaldoIniziale (se presente) di:
   +Importo  se Entrata e mv.Modalita.ContoId = c.Id
   −Importo  se Uscita  e mv.Modalita.ContoId = c.Id
   +Importo  se Giroconto e mv.ModalitaDestinazione.ContoId = c.Id
   −Importo  se Giroconto e mv.Modalita.ContoId = c.Id
```

Un giroconto tra due modalità dello stesso conto contribuisce +x −x = 0 senza casi speciali:
in LINQ si sommano due termini separati (origine e destinazione) invece del singolo `Sum`
con ternario usato oggi, che con origine e destinazione sullo stesso conto conterebbe un solo
lato. Solo conti `Attivo`, ordinati per `Ordine`, `Nome`. Il collegamento è letto al momento
della richiesta: spostare una modalità di conto sposta anche lo storico (scelta coerente con
"saldo mai memorizzato").

### D3. API

Tutti sotto `/api/v1/abitazioni/{abitazioneId}`, tag "Conti", errori ProblemDetails.

| Metodo | Path | Request | Response |
|---|---|---|---|
| GET | `/conti?includiInattivi=bool` | — | 200 `ContoDto[]` |
| GET | `/conti/{id}` | — | 200 `ContoDto` (con `modalita`), 404 |
| POST | `/conti` | `ContoRichiesta` | 201 `ContoDto`, 400, 409 |
| PUT | `/conti/{id}` | `ContoRichiesta` | 200 `ContoDto`, 400, 404, 409 |
| DELETE | `/conti/{id}` | — | 204 (cancella o disattiva), 404 |
| PUT | `/conti/ordine` | `VoceOrdine[]` | 204, 400 |
| GET | `/conti/saldi` | — | 200 `SaldiContiDto` |

```
ContoRichiesta { nome, istituto?, intestatariUtenteIds: int[] = [], saldoIniziale = 0,
                 dataSaldoIniziale?, icona?, ordine?, attivo? }
ContoDto { id, nome, istituto, intestatari: [{ utenteId, nome }], saldoIniziale,
           dataSaldoIniziale, icona, ordine, attivo,
           modalita: [{ id, nome, tipo, attiva }] }
SaldiContiDto { conti: [{ id, nome, intestatari: [{utenteId, nome}], saldo }], totale }
```

Validazione (FluentValidation): nome obbligatorio ≤ 60, istituto ≤ 80, icona valida,
`saldoIniziale` precisione (12,2), `intestatariUtenteIds` senza duplicati, ciascuno membro
attuale dell'abitazione **oppure** già intestatario del conto in modifica (ex membri conservati).
In PUT gli intestatari vengono sostituiti dall'elenco ricevuto (diff: si cancellano i mancanti,
si aggiungono i nuovi).

**Modalità di pagamento** (BREAKING):
- `ModalitaPagamentoRichiesta`: via `contoAddebitoId`, `saldoIniziale`, `dataSaldoIniziale`;
  nuovo `contoId?`. Il `contoId` deve esistere nell'abitazione (filtro globale) ed essere attivo,
  salvo che sia già quello della modalità → altrimenti 400 su `contoId`. I campi rimossi, se
  inviati, sono ignorati dal deserializzatore.
- `ModalitaPagamentoDto`: via `contoAddebitoId`, `saldoIniziale`, `dataSaldoIniziale`; nuovi
  `contoId`, `contoNome`, `intestatarioUnicoContoId` (l'unico intestatario del conto se ne ha
  esattamente uno, altrimenti null) per il pagatore proposto lato client.
- Rimosso `GET /modalita-pagamento/saldi` e `SaldiEndpoints`.
- Rimosse le regole su Carta/Conto in `Modifica` (cambio tipo con carte collegate).

### D4. Eliminazione

`DELETE /conti/{id}`: se esiste almeno una modalità (attiva o no) con quel `ContoId` → `Attivo =
false`; altrimenti cancellazione fisica (gli intestatari vanno in cascata). Nessun nuovo metodo su
`IUsoAnagrafiche` serve oltre a `ContoUsatoAsync` per uniformità con le altre anagrafiche.

### D5. Pagatore proposto

Backend `RipartizioneMovimenti.PropostaAsync`: seleziona in un'unica query
`TitolareUtenteId ?? (Conto.Intestatari.Count == 1 ? Conto.Intestatari.First().UtenteId : null)`
e verifica l'appartenenza ai membri attuali come oggi. Frontend `divisione.ts`: stessa regola
con `titolareUtenteId ?? intestatarioUnicoContoId`. Le due implementazioni restano allineate da
test su entrambi i lati.

### D6. Dati iniziali

`DatiInizialiAnagrafiche.CreaAsync` crea il `Conto` "Conto corrente" (icona `business`, ordine 0,
senza intestatari) e la modalità "Conto corrente" con `Conto` di navigazione impostata (un solo
`SaveChanges` del chiamante). La guardia "già esistono anagrafiche" include `db.Conti`.

### D7. Migrazione `AddConti`

Migration EF Core generata, con SQL manuale tra la creazione delle tabelle e il drop delle
colonne, in quest'ordine:

1. `CREATE TABLE "Conto"`, `"IntestatarioConto"`, indice nome univoco in SQL; `ADD COLUMN
   "ContoId"` su `ModalitaPagamento`.
2. `INSERT INTO "Conto" (AbitazioneId, Nome, SaldoIniziale, DataSaldoIniziale, Icona, Ordine,
   Attivo, CreatoIl, ModificatoIl) SELECT ... FROM "ModalitaPagamento" WHERE "Tipo" = <Conto>`
   (stessi valori, `Attivo = Attiva`, timestamp `now()`).
3. `UPDATE "ModalitaPagamento" m SET "ContoId" = c."Id" FROM "Conto" c WHERE m."Tipo" = <Conto>
   AND c."AbitazioneId" = m."AbitazioneId" AND c."Nome" = m."Nome"` — il nome è univoco per
   abitazione sia tra le modalità sia tra i conti, quindi l'abbinamento è esatto.
4. `UPDATE` delle carte: `"ContoId"` = `ContoId` della modalità indicata da `"ContoAddebitoId"`.
5. `INSERT INTO "IntestatarioConto"` dal `TitolareUtenteId` delle modalità di tipo Conto non nullo.
6. Drop FK/indice/colonne `ContoAddebitoId`, `SaldoIniziale`, `DataSaldoIniziale`; aggiunta FK
   composita e indice su `ContoId`.

`Down`: ripristina le colonne e riporta `SaldoIniziale`/`DataSaldoIniziale` e `ContoAddebitoId`
dalle tabelle dei conti per le modalità di tipo Conto (best effort; i conti creati dopo vanno persi).

### D8. Frontend

- `core/modelli.ts`: `Conto`, `ContoRichiesta`, `SaldiConti`; `ModalitaPagamento` aggiornato;
  rimossi `Saldi`/`SaldoModalita`.
- `anagrafiche/conti.service.ts` (CRUD, ordine, saldi), `anagrafiche/conti-anagrafica.page.*`
  (elenco con saldo, totale, riordino, swipe elimina — come `modalita-pagamento.page`),
  `anagrafiche/conto-modale.component.*` (nome, istituto, intestatari multi-select tra i membri,
  saldo iniziale e data, icona, elenco in sola lettura delle modalità collegate).
- Rotta `/tabs/impostazioni/conti` e voce "Conti" in `impostazioni.page.html` prima di
  "Modalità di pagamento".
- `modalita-modale`: via saldo iniziale e "conto di addebito"; campo "Conto" (tutti i tipi) con
  lookup e «+ Nuovo…» che apre `conto-modale`.
- `modalita-pagamento.page`: via saldi e totale; sottotitolo "· su <conto>".

## Risks / Trade-offs

- [Perdita del saldo iniziale delle modalità non di tipo Conto (es. Contanti, Satispay)] →
  accettata dall'utente; prima della migration in produzione si estrae l'elenco delle modalità
  non di tipo Conto con saldo iniziale ≠ 0 per poterle ricreare a mano come conti.
- [Saldo cambia per conti con carte collegate: prima la carta aveva saldo proprio, ora incide sul
  conto] → è il comportamento voluto; lo segnaliamo nelle note di rilascio.
- [Client PWA in cache con la versione vecchia chiama `/modalita-pagamento/saldi` (404) o invia
  `saldoIniziale`] → l'app è a client unico distribuito insieme all'API; il service worker
  aggiorna alla prima apertura. I campi in più vengono ignorati.
- [Regola del pagatore proposto duplicata backend/frontend] → test con gli stessi casi su
  entrambi i lati (D5).
- [Conflitto con la change `add-offline` in corso, che mette in cache le anagrafiche] → chi
  applica per seconda aggiunge i conti alla cache; annotato nella proposta.

## Migration Plan

1. Prima del merge: query su Neon (branch production) per elencare le modalità non di tipo Conto
   con saldo iniziale ≠ 0 (vedi Risks).
2. Merge su main: la pipeline `backend.yml` applica la migration `AddConti` con l'efbundle e poi
   distribuisce l'API su Cloud Run; segue il deploy della PWA su Firebase Hosting.
3. Rollback: efbundle/`dotnet ef database update <migration precedente>` esegue `Down` (vedi D7)
   e si ridistribuiscono le versioni precedenti di API e PWA.

## Offline dei conti (delega da `add-offline`)

La change `add-offline` è archiviata e ha lasciato fuori le anagrafiche dalla scrittura offline;
la lettura offline dell'anagrafica Conti è responsabilità di questa change.

- `conti.service.ts` legge tramite `CacheDatiService.leggi` con chiavi `chiaveCache(abitazioneId,
  'conti?…')` per l'elenco e `chiaveCache(abitazioneId, 'conti/saldi')` per i saldi, come
  `categorie.service`/`modalita-pagamento.service`. I dati in cache sono per abitazione e utente
  (archivio già separato per utente).
- Il DTO delle modalità porta già `contoId`/`contoNome`, quindi elenco modalità e modulo
  movimento mostrano il conto dalla cache esistente delle modalità, senza nuove chiavi.
- La pagina Conti mostra il banner con la data dei dati quando l'origine è `cache`; le azioni di
  scrittura (+, swipe, riordino, «+ Nuovo…» nella modale modalità) sono disabilitate offline con
  "Serve la connessione", come le altre anagrafiche. Nessuna coda per i conti.
- I saldi sono quelli dell'ultimo caricamento: i movimenti in coda non li modificano.
