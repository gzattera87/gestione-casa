# Design

## Context

- `Utenza` ha `Tipo` (enum `TipoUtenza`), usato per unità predefinita, icona e colore: resta com'è.
- `Categoria` classifica i movimenti (Entrata/Uscita); il pagamento di una bolletta usa sempre le
  categorie di sistema "Utenze" / "Rimborsi utenze".
- `Fornitore` è il modello di anagrafica semplice da replicare (FK composita, indice
  `lower(Nome)`, disattivazione se usato, cache offline, `appLookupNuovo`).
- `dashboard/utenze` ripartisce le bollette per competenza con `RipartizioneMensile`; i conguagli
  oggi sono riconoscibili solo dall'importo negativo.

## Goals / Non-Goals

**Goals:** classificazione configurabile delle utenze, flag e quota di conguaglio, analisi in
Dashboard.

**Non-Goals:** toccare categorie dei movimenti, soglie o statistiche di cassa; icona, colore e
ordine per la categoria utenza; attribuire la quota di conguaglio ai periodi passati.

## Decisions

### Entità separata `CategoriaUtenza`
Riusare `Categoria` richiederebbe un terzo "tipo" che non è di movimento e inquinerebbe i
filtri, le soglie e i moduli esistenti. Un enum non sarebbe configurabile.

| Tabella `CategoriaUtenza` | Tipo | Vincoli |
|---|---|---|
| `Id` | int identity | PK |
| `AbitazioneId` | int | FK `Abitazione`, cascade |
| `Nome` | varchar(60) | NOT NULL |
| `Attiva` | boolean | NOT NULL, default true |
| `CreatoIl`, `ModificatoIl` | timestamptz | audit |

Indice UNIQUE `(AbitazioneId, lower(Nome))` creato in SQL; alternate key `(AbitazioneId, Id)`.

- `Utenza.CategoriaUtenzaId int NULL`, FK composita `(AbitazioneId, CategoriaUtenzaId)`,
  `NoAction`, con relativo indice.
- `Bolletta.Conguaglio boolean NOT NULL DEFAULT false`, check `"Importo" > 0 OR "Conguaglio"`.
- `Bolletta.QuotaConguaglio numeric(12,2) NULL`, check
  `"QuotaConguaglio" IS NULL OR ("Conguaglio" AND "QuotaConguaglio" <> 0)`.

### Importo negativo ⇒ conguaglio
Il dominio imposta `Conguaglio = richiesta.Conguaglio || Importo < 0`, senza errori di
validazione: i client e le ricorrenze esistenti continuano a funzionare. Nel modulo, con importo
negativo il toggle è attivo e disabilitato.

### Quota di conguaglio facoltativa
`QuotaConguaglio` è la parte di `Importo` già compresa nel totale. `NULL` = l'intera bolletta:
non si copia `Importo`, così correggendo l'importo la quota resta coerente. Scartata la quota
obbligatoria (un dato in più anche quando coincide col totale).

La quota ha segno libero, diverso da zero, senza limiti rispetto a `Importo` (un credito dentro
una bolletta da pagare, o acconti stornati). Se `Conguaglio` risulta `false` il server la azzera a
`NULL` senza errore. La quota non entra nel movimento di pagamento né nel costo unitario.

### Endpoint

Base `/api/v1/abitazioni/{abitazioneId}`.

| Metodo e path | Request | Response |
|---|---|---|
| `GET /categorie-utenza?includiInattive=` | - | `[{id, nome, attiva}]` per nome |
| `GET /categorie-utenza/{id}` | - | `{id, nome, attiva}` / 404 |
| `POST /categorie-utenza` | `{nome}` | 201 / 400 / 409 |
| `PUT /categorie-utenza/{id}` | `{nome, attiva?}` | 200 / 400 / 404 / 409 |
| `DELETE /categorie-utenza/{id}` | - | 204 cancellata, 200 con DTO se disattivata |
| `POST`,`PUT /utenze` | + `categoriaUtenzaId?` | DTO + `categoriaUtenzaId`, `categoriaUtenzaNome` |
| `POST`,`PUT /bollette` | + `conguaglio?` (default false), `quotaConguaglio?` | DTO + `conguaglio`, `quotaConguaglio` |

`GET /dashboard/utenze?anno=` aggiunge:
- `utenze[].categoriaUtenzaId`
- `categorie: [{id|null, nome, totale, totaleAnnoPrecedente, conguagli,
  conguagliAnnoPrecedente, mesi: [{mese, totale, totaleAnnoPrecedente}] (12)}]`, per totale
  decrescente, con "Senza categoria" (`id: null`) in coda.
- `conguagli` somma `QuotaConguaglio ?? Importo` delle bollette di conguaglio, ripartita con
  `RipartizioneMensile` sullo stesso periodo della bolletta.

`GET /dashboard/costi-unitari` aggiunge `serie[].categoriaUtenzaId`.

### Aggregazione sul server, filtro sul client
Il server manda già i mesi per categoria, compreso l'anno precedente; il filtro non richiede
chiamate né parametri nuovi. Il client non può ricavare il confronto per categoria dai dati
attuali, perché per l'anno precedente ha solo il totale mensile. Il riquadro "Utenze <anno>" in
alto resta il totale complessivo.

`utenze[]` continua a contenere solo le utenze con quote nell'anno; `categorie[]` include anche
quelle presenti solo nell'anno precedente.

## Risks / Trade-offs

- [La quota riguarda consumi passati ma è ripartita sul periodo della bolletta] → accettato:
  l'analisi mostra quando il conguaglio è stato addebitato.
- [Quota non indicata su una bolletta mista: conta per intero] → aiuto testuale sotto il campo.
- [Client PWA non aggiornato che modifica un'utenza o bolletta azzera i nuovi campi] → finestra
  breve, l'app segnala la nuova versione; nessuna gestione dedicata.
- [Cache offline con utenze o bollette senza i nuovi campi] → campi trattati come assenti.

## Migration Plan

Una migration EF Core che: crea tabella, colonne e vincoli; inserisce "Spesa energetica" per
ogni abitazione; la assegna alle utenze con `Tipo` 1 (Luce) o 2 (Gas); imposta
`Conguaglio = true` dove `Importo < 0` **prima** di aggiungere il check. Le nuove abitazioni
ricevono la categoria da `DatiInizialiAnagrafiche`. Deploy: migration e API, poi PWA. Rollback:
le colonne aggiunte sono ignorate dall'API precedente (default sul database); la `Down` le rimuove.
