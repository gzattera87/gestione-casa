# Design

## Context

L'importo del movimento di pagamento è deciso in un solo punto, `Bolletta.AllineaMovimento`
(`Math.Abs(Importo)`), usato da pagamento, modifica di bolletta pagata e ricorrenze con pagamento
automatico (queste generano sempre `Conguaglio = false`). Le quote di ripartizione
(`QuotaMovimento`, somma = importo del movimento) vengono ricalcolate da
`RipartizioneMovimenti.ApplicaAsync`. Le migrazioni sono applicate in deploy con `efbundle`.

Entità toccate (schema invariato):

| Tabella | Colonne | Vincoli |
|---|---|---|
| `Bolletta` | `Importo numeric(12,2)`, `Conguaglio boolean`, `QuotaConguaglio numeric(12,2) NULL`, `MovimentoId int NULL` | `CK_Bolletta_Conguaglio`, `CK_Bolletta_QuotaConguaglio`, `CK_Bolletta_Pagamento` |
| `Movimento` | `Importo numeric(12,2)` | invariati |
| `QuotaMovimento` | `Importo numeric(12,2)` | `CK_QuotaMovimento_Importo` (≥ 0), indice unico `(MovimentoId, UtenteId)` |

Nessun nuovo indice.

## Goals / Non-Goals

**Goals:** una sola regola nel dominio; dati storici coerenti.

**Non-Goals:** cambiare dashboard, costo unitario o statistiche di conguaglio; registrare la quota
sottratta come movimento separato; cambiare la forma delle API.

## Decisions

**Regola nel dominio.** Nuova proprietà calcolata `Bolletta.ImportoMovimento` (ignorata da EF),
usata da `AllineaMovimento`:

```
Importo > 0 && QuotaConguaglio > 0 && QuotaConguaglio < Importo
    ? Importo - QuotaConguaglio
    : Math.Abs(Importo)
```

Il ripiego sull'importo pieno copre le bollette storiche con quota ≥ importo e garantisce un
movimento sempre positivo. Alternativa scartata: azzerare quelle quote in migrazione, che
perderebbe dati usati dalle statistiche.

**Validazione solo applicativa.** `BollettaRichiesta`: se `Conguaglio`, `Importo > 0` e
`QuotaConguaglio > 0`, allora `QuotaConguaglio < Importo`. Nessun check sul database, perché i
dati storici potrebbero violarlo.

**Migrazione dati in SQL** (`migrationBuilder.Sql`, coerente con le migrazioni esistenti). Per le
bollette pagate che soddisfano la condizione sopra:
1. `Movimento.Importo = Bolletta.Importo - Bolletta.QuotaConguaglio`;
2. ogni `QuotaMovimento` del movimento viene riscalata in centesimi interi
   (`vecchia * nuovoTotale / vecchioTotale`), con i centesimi residui ai resti maggiori e a parità
   all'`UtenteId` minore, come `CalcoloQuote`;
3. `ModificatoIl = now()` sulle righe toccate.

Si riscalano le quote salvate invece di ricalcolarle con i pesi attuali: cambiare i pesi non deve
modificare spese passate, e le divisioni personalizzate conservano le proporzioni. `Down` riporta
i movimenti a `abs(Bolletta.Importo)` riscalando allo stesso modo (le quote possono differire di
centesimi dagli originali).

**Endpoint** (forma invariata; `{base}` = `/api/v1/abitazioni/{abitazioneId}/bollette`):

| Metodo e path | Request | Response |
|---|---|---|
| `POST {base}` | `BollettaRichiesta` | 201 `BollettaDto`; 400 su `quotaConguaglio` |
| `PUT {base}/{id}` | `BollettaRichiesta` | 200 `BollettaDto`; 400 su `quotaConguaglio`; 404 |
| `POST {base}/{id}/pagamento` | `{ data, modalitaPagamentoId }` | 200 `BollettaDto`; movimento con `ImportoMovimento` |

I path non cambiano.

**Frontend.** Una funzione pura `importoMovimento(bolletta)` replica la regola per il modulo di
pagamento, senza nuovi campi nel DTO (funziona anche con i dati salvati sul dispositivo).
Il modulo bolletta valida la quota e aggiorna testo d'aiuto e nota sulla bolletta pagata.

## Risks / Trade-offs

- [I saldi dei conti salgono della quota sottratta e possono non coincidere con l'estratto conto,
  se l'addebito reale è l'intera bolletta] → scelta esplicita del committente; dopo il deploy
  controllare i saldi dei conti interessati.
- [I saldi tra membri cambiano anche per periodi già conguagliati] → le voci dare/avere non
  vengono modificate; verificare il riepilogo dopo il deploy.
- [La dashboard mostra costo utenze (bollette) diverso dalle uscite "Utenze" (movimenti)] →
  atteso, il costo utenze resta quello fatturato.
- [Regola duplicata tra backend e frontend] → test con gli stessi casi su entrambi.

## Migration Plan

Backup o branch Neon prima del deploy, poi il flusso normale (`efbundle` prima della nuova API).
Rollback: `Down` della migrazione e versione precedente dell'applicazione.
