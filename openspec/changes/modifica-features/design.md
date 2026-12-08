# Design

## Context

Vedi proposal.md per la motivazione. Stato attuale rilevante:

- `Categoria` (Id, AbitazioneId, Nome, Tipo, Icona, Colore, Ordine, DiSistema, Attiva) ha una
  chiave alternativa `(AbitazioneId, Id)` usata dalle FK composite di Movimento e Bolletta.
- `Utenza.ModalitaPagamentoId` è già una "modalità abituale": FK composita
  `(AbitazioneId, ModalitaPagamentoId) → ModalitaPagamento(AbitazioneId, Id)`, `NoAction`,
  validata da `UtenzeEndpoints.VerificaModalitaAsync` (esiste nell'abitazione, attiva salvo se
  già associata). È il modello da replicare per la categoria.
- Le entità `IDiAbitazione` hanno un filtro globale per abitazione e l'`AbitazioneId` viene
  impostato da `CasaDbContext` in salvataggio.
- `BollettaDto` ha già `Avvisi: List<string>` per gli avvisi non bloccanti di sovrapposizione;
  `MovimentoDto` non ha avvisi.
- Frontend: `BollettePage.filtri` parte da `{}` ("Tutti gli anni"); `MovimentoModaleComponent`
  imposta la modalità predefinita in apertura; `PagamentoModaleComponent` sceglie
  `modalitaAbitualeId ?? predefinita`.

## Goals / Non-Goals

**Goals:**
- Soglie persistite per categoria con vincoli nel DB, avvisi calcolati lato server in modo che
  qualsiasi client li riceva.
- Riutilizzare i pattern già presenti (FK composite, filtro abitazione, avvisi nel DTO).

**Non-Goals:**
- Nessuna notifica push/e-mail, nessun avviso in dashboard o nell'elenco categorie
  (l'utente ha scelto solo l'avviso al salvataggio).
- Nessun budget per modalità di pagamento, membro o utenza; nessuna soglia su entrate.
- Nessuna memoria degli avvisi già mostrati (vedi Decisione 4).

## Decisions

### 1. Tabella `SogliaSpesa` figlia di `Categoria`

| Colonna | Tipo | Vincoli |
|---|---|---|
| `Id` | int | PK, IDENTITY |
| `AbitazioneId` | int | NOT NULL, FK → Abitazione (Cascade) |
| `CategoriaId` | int | NOT NULL, FK composita `(AbitazioneId, CategoriaId)` → `Categoria(AbitazioneId, Id)` ON DELETE CASCADE |
| `Periodo` | smallint | NOT NULL, enum `PeriodoSoglia` (Mensile = 1, Annuale = 2), `CK_SogliaSpesa_Periodo IN (1, 2)` |
| `Importo` | numeric(12,2) | NOT NULL, `CK_SogliaSpesa_Importo > 0` |
| `PercentualeAvviso` | smallint | NOT NULL, `CK_SogliaSpesa_PercentualeAvviso BETWEEN 1 AND 100` |
| `CreatoIl`, `ModificatoIl` | timestamptz | audit standard (`ConfiguraEntita`) |

Indice `IX_SogliaSpesa_AbitazioneId_CategoriaId`. `SogliaSpesa : Entita, IDiAbitazione` così
eredita il filtro per abitazione. Il limite di 4 soglie è applicato dal validatore (un vincolo
DB richiederebbe un trigger; l'unico scrittore è l'endpoint categorie).

*Alternative*: colonne fisse sulla categoria (4 × 3 colonne) – scartata perché rigida e piena
di NULL; JSON in una colonna `jsonb` – scartata perché perde i vincoli e la convenzione Id int.

Le soglie si eliminano fisicamente (non sono anagrafiche referenziate). Alla cancellazione
fisica di una categoria mai usata il cascade le rimuove.

### 2. Soglie e modalità dentro la risorsa categoria (sostituzione completa)

Nessun endpoint separato: le soglie viaggiano in `CategoriaRichiesta`/`CategoriaDto`, il
modulo categoria le salva insieme al resto. In `Modifica` le soglie esistenti si confrontano
per `Id`: aggiornate quelle presenti, create quelle senza `Id`, cancellate le mancanti; un
`Id` non appartenente alla categoria → 400.

*Alternativa*: `/categorie/{id}/soglie` CRUD – scartata, più chiamate per un editor che è già
un unico modulo.

Endpoint toccati (prefisso `/api/v1/abitazioni/{abitazioneId}`):

| Metodo | Path | Request | Response |
|---|---|---|---|
| GET | `/categorie`, `/categorie/{id}` | – | `CategoriaDto` + `modalitaPagamentoId?`, `modalitaPagamentoNome?`, `soglie: SogliaSpesaDto[]` |
| POST | `/categorie` | `CategoriaRichiesta` + `modalitaPagamentoId?`, `soglie?: SogliaSpesaRichiesta[]` (null = nessuna) | 201 `CategoriaDto` |
| PUT | `/categorie/{id}` | come POST; `soglie` null = invariate, `[]` = rimuovi tutte | 200 `CategoriaDto` |
| POST | `/movimenti` | invariata | 201 `MovimentoDto` + `avvisiSoglia: AvvisoSogliaDto[]` |
| PUT | `/movimenti/{id}` | invariata | 200 `MovimentoDto` + `avvisiSoglia` |
| POST | `/bollette/{id}/pagamento` | invariata | 200 `BollettaDto` + `avvisiSoglia` |

```
SogliaSpesaDto       { id, periodo: "Mensile"|"Annuale", importo, percentualeAvviso }
SogliaSpesaRichiesta { id?, periodo, importo, percentualeAvviso }
AvvisoSogliaDto      { sogliaId, categoriaId, categoriaNome, periodo, inizioPeriodo, finePeriodo,
                       importoSoglia, percentualeAvviso, speso, percentualeRaggiunta, superata }
```

`soglie: null` in PUT = invariate mantiene compatibili i client che non conoscono il campo.
`percentualeRaggiunta` è intera, arrotondata per difetto (250/300 → 83); `superata` =
`speso > importoSoglia`. Nelle liste (`GET /movimenti`, elenco bollette) `avvisiSoglia` è
vuoto: si calcola solo in scrittura.

Validazione (FluentValidation): `soglie.Count ≤ 4`; `importo > 0`, scala 12,2;
`percentualeAvviso` 1–100; `periodo` nel enum; `soglie` non vuote con `tipo = Entrata` → 400.
`modalitaPagamentoId`: stessa logica di `UtenzeEndpoints.VerificaModalitaAsync`; la si estrae
in un helper condiviso (`Anagrafiche/VerificheModalita.cs`) usato da utenze e categorie.

### 3. Modalità abituale sulla categoria

Colonna `Categoria.ModalitaPagamentoId int NULL`, FK composita
`(AbitazioneId, ModalitaPagamentoId) → ModalitaPagamento(AbitazioneId, Id)` `NoAction`, come
per `Utenza`; indice sulla FK. `UsoAnagraficheMovimenti.ModalitaPagamentoUsataAsync` aggiunge
`|| db.Categorie.AnyAsync(c => c.ModalitaPagamentoId == id)`.

Proposta lato client:
- `MovimentoModaleComponent`: un flag `modalitaToccata` diventa true quando l'utente cambia a
  mano `modalitaPagamentoId`. Al cambio di `categoriaId`, solo per un nuovo movimento e se non
  toccata, imposta `categoria.modalitaPagamentoId` se attiva, altrimenti la predefinita. I
  `setValue` programmatici usano `{ emitEvent: false }` o si distinguono dall'input utente
  tramite `(ionChange)` sul select, per non alzare il flag.
- `BollettePage.paga`: passa al modale anche `modalitaCategoriaId`, ricavata dalla categoria di
  sistema ("Utenze" per importo ≥ 0, "Rimborsi utenze" se negativo). Ordine:
  abituale utenza → abituale categoria → predefinita (sempre filtrando le attive).
  Per individuare le categorie di sistema la pagina carica le categorie con
  `includiInattive`; si riconoscono da `diSistema` + `tipo`.

### 4. Calcolo avvisi lato server, senza stato

Servizio `IAvvisiSoglia` in `Casa.Infrastructure` (o `Casa.Api/Soglie`):
`Task<List<AvvisoSogliaDto>> CalcolaAsync(int? categoriaId, TipoMovimento tipo, DateOnly data, ct)`.
Se tipo ≠ Uscita o categoria nulla → lista vuota. Altrimenti carica le soglie della categoria
e, con una query per periodo, somma `Movimenti.Importo` con `Tipo = Uscita`,
`CategoriaId = categoriaId`, data nel mese/anno della `data`. Restituisce le soglie con
`speso * 100 >= importo * percentualeAvviso` (aritmetica decimal, nessun float).
Chiamato dopo `SaveChangesAsync` in `MovimentiEndpoints.Crea/Modifica` e
`BolletteEndpoints.Paga`, quindi il movimento appena salvato è già nella somma.

Si avvisa a **ogni** salvataggio che lascia la spesa sopra il livello, non solo
all'attraversamento: è prevedibile, non richiede stato e rispetta la scelta "avviso al
salvataggio". *Alternativa*: avvisare solo quando la spesa passa da sotto a sopra il livello
(richiede la spesa prima della modifica, complicata per modifiche che cambiano data o
categoria) – scartata; rivalutabile se gli avvisi risultano invadenti.

In modifica, se il movimento cambia categoria o data, si valuta solo la situazione nuova.

### 5. Toast lato client

Helper `shared/avvisi-soglia.ts` con `testoAvviso(a: AvvisoSoglia): string`
("Spesa alimentare: 250,00 € su 300,00 € questo mese (83%)"; "quest'anno" per le annuali,
"oltre la soglia" se `superata`) e uso da `MovimentiPage` e `BollettePage` dopo il dismiss
con il dato restituito dal modale; più avvisi sono uniti in un solo toast `warning` (5 s).
Il modale movimento chiude già con `dismiss(salvato, 'salvato')`: `MovimentiPage` deve solo
leggere `data` oltre a `role`.

### 6. Filtro anno Bollette

`filtri = signal<FiltriBollette>({ anno: new Date().getFullYear() })`. Il signal vive nella
pagina, che Ionic tiene in memoria tra le schede: la scelta resta finché l'app non viene
riaperta (scenario "Filtro mantenuto nella sessione"). Il testo "Nessuna bolletta corrisponde
ai filtri" resta corretto perché `anno` è valorizzato. Nessuna modifica backend.

## Risks / Trade-offs

- [Bollette scadute di anni precedenti nascoste dal filtro di default] → il filtro anno usa il
  periodo di competenza: una bolletta dicembre 2025 scaduta e non pagata non compare nel 2026.
  Mitigazione: l'utente può scegliere "Tutti gli anni"; si valuta in un change successivo un
  richiamo "N bollette scadute in altri anni".
- [Avvisi ripetuti a ogni movimento oltre soglia] → accettato (Decisione 4); il toast è breve
  e non blocca.
- [Costo query in scrittura] → al massimo 2 aggregazioni (mese e anno) per salvataggio su un
  indice `(AbitazioneId, CategoriaId, Data)` dei movimenti; verificare che esista, altrimenti
  aggiungerlo nella stessa migrazione.
- [Concorrenza sulla sostituzione delle soglie] → ultimo salvataggio vince, come per gli altri
  campi della categoria; volume e numero di utenti per abitazione sono minimi.

## Migration Plan

1. Migrazione EF `AddSoglieModalitaCategoria`: colonna `Categoria.ModalitaPagamentoId` (NULL,
   nessun backfill), tabella `SogliaSpesa` con vincoli e indici. Additiva, nessun dato esistente
   modificato.
2. Deploy backend (Cloud Run) prima del frontend: i nuovi campi sono opzionali, il vecchio
   frontend continua a funzionare (`soglie` null = invariate).
3. Deploy PWA.
4. Rollback: ripristinare la revisione Cloud Run precedente; la migrazione `Down` elimina tabella
   e colonna (si perdono le soglie e le modalità di categoria inserite nel frattempo).
