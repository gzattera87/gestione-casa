# Design

## Context

- `Movimento` non ha un proprietario: ha `CreatoDaUtenteId` (chi l'ha registrato) e
  `ModalitaPagamentoId`. La modalità ha `ContoId?` e `TitolareUtenteId?`; il conto ha gli
  intestatari in `IntestatarioConto` (0 = comune, 1 = personale, >1 = cointestato).
- Il filtro globale di EF Core (`HasQueryFilter`) isola già i dati per `AbitazioneId`; l'utente
  corrente è disponibile tramite `IUtenteCorrente`.
- `DashboardEndpoints` aggrega oggi solo le uscite (`/spese`, `/utenze`, `/costi-unitari`).
- `MovimentiEndpoints` legge con `db.Movimenti` in elenco, dettaglio, modifica, eliminazione e
  creazione idempotente (`GiaRegistratoAsync`).
- Le entrate di bolletta (conguagli a credito) nascono da `BolletteEndpoints` e si gestiscono solo
  dalla bolletta.

## Goals / Non-Goals

**Goals:**
- Una sola definizione della regola di proprietà, traducibile in SQL, riusata da dashboard,
  movimenti, import e DTO delle modalità.
- Nessuna modifica al modello dati.

**Non-Goals:**
- Saldi dei conti (Impostazioni → Conti): restano visibili a tutti, come richiede la spec `conti`.
- Ricorrenze di tipo Entrata: elenco e importi restano visibili a tutti; i movimenti che generano
  seguono invece la nuova regola.
- Spesa per membro e ripartizione: riguardano solo le uscite, non cambiano.
- Riservatezza delle uscite.

## Decisions

### D1. Regola come espressione LINQ in `Casa.Infrastructure`

Nuova classe statica `Casa.Infrastructure.Movimenti.VisibilitaEntrate`:

```csharp
// Modalità su cui un'entrata è dell'utente o condivisa.
public static Expression<Func<ModalitaPagamento, bool>> ModalitaPerEntrate(int utenteId) =>
    m => m.ContoId != null
        ? !m.Conto!.Intestatari.Any() || m.Conto.Intestatari.Any(i => i.UtenteId == utenteId)
        : m.TitolareUtenteId == null || m.TitolareUtenteId == utenteId;

// Movimento visibile all'utente: uscite, giroconti, rimborsi di bolletta e entrate sue o condivise.
public static Expression<Func<Movimento, bool>> Visibile(int utenteId) => ...
//   m.Tipo != Entrata || m.Bolletta != null || <ModalitaPerEntrate applicata a m.ModalitaPagamento>
```

La composizione usa un piccolo `ExpressionVisitor` interno di sostituzione del parametro (il
progetto non usa LinqKit e non serve aggiungerlo), così EF Core la traduce in `EXISTS` su
`IntestatariConto`. Il filtro globale per abitazione vale anche nelle sottoquery.

- *Perché "conto unico intestatario = mia" e "cointestato con me = condivisa"*: dal punto di vista
  di chi consulta l'effetto è lo stesso (visibile); la distinzione serve solo a nominare i casi
  nella spec, quindi il codice calcola solo "visibile sì/no".
- *Alternativa scartata*: filtro globale EF basato sull'utente corrente. Toccherebbe anche saldi
  dei conti, ripartizione e verifiche di uso delle anagrafiche (`IUsoAnagrafiche`), dove le
  entrate di altri devono continuare a contare; un filtro esplicito nei soli endpoint interessati
  è più prevedibile.
- *Alternativa scartata*: colonna `ProprietarioUtenteId` sul movimento. Richiede migration e
  disallineamento quando cambiano conto o intestatari; la spec chiede il calcolo al momento.

### D2. Movimenti

- `Elenco`: `query = query.Where(VisibilitaEntrate.Visibile(utente.Id))` prima dei filtri; i totali
  usano la stessa `query`, quindi escludono le entrate di altri.
- `Dettaglio`, `CaricaDtoAsync`: filtro di visibilità → `null` → 404.
- `Modifica`: carica il movimento con il filtro di visibilità (404 se di altri); poi, se il nuovo
  tipo è Entrata, verifica che la modalità richiesta soddisfi `ModalitaPerEntrate` (400 su
  `modalitaPagamentoId`). In modifica la verifica vale anche se la modalità non cambia, così la
  regola resta un invariante.
- `Elimina`: `ExecuteDeleteAsync` con il filtro di visibilità; 0 righe → 404.
- `Crea`: stessa verifica di `Modifica` prima del salvataggio. `GiaRegistratoAsync` resta senza
  filtro: la chiave è generata dal client che ha creato il movimento, e la risposta ripetuta deve
  restare idempotente.
- La verifica sulla modalità sta in `VerificaRiferimentiAsync` (estensione già usata da
  movimenti e ricorrenze) con un parametro opzionale `utenteId`, così l'ordine degli errori resta
  quello attuale; la modalità di un'altra abitazione continua a dare il 400 esistente.

### D3. Import (Excel/CSV)

`AnagraficheAttive` carica anche l'insieme degli Id delle modalità utilizzabili per le entrate
dell'utente corrente (`ModalitaPerEntrate`). `ValidatoreRighe.Valida` aggiunge l'errore
"La modalità «X» è di un altro membro: non puoi registrarvi entrate." per le righe di tipo Entrata.
Il controllo dei duplicati con i movimenti esistenti resta invariato.

### D4. Dashboard: `GET /api/v1/abitazioni/{abitazioneId}/dashboard/entrate?anno=2027`

Stessa forma di `/spese` senza i membri, per riusare grafici e calcoli del frontend:

```jsonc
// 200 EntrateAnnoDto
{
  "anno": 2027,
  "mesi": [ { "mese": 1, "totale": 2250.00, "totaleAnnoPrecedente": 2000.00,
              "categorie": [ { "categoriaId": 7, "importo": 2100.00 } ] } /* 12 mesi */ ],
  "totale": 27000.00,
  "totaleAnnoPrecedente": 25000.00,
  "categorie": [ { "id": 7, "nome": "Stipendio", "colore": "#2E7D32", "icona": "briefcase",
                   "attiva": true, "totale": 25200.00 } ]
}
// 400 ProblemDetails su "anno" fuori da 2000–2100; 404 se l'utente non è membro.
```

Implementazione: la query di `Spese` viene estratta in un helper `AggregaPerMeseCategoriaAsync`
(tipo, filtro aggiuntivo) usato da entrambi gli endpoint; per le entrate il filtro è
`Visibile(utente.Id)`. DTO nuovi: `EntrateAnnoDto(int Anno, List<MeseSpesaDto> Mesi, decimal Totale,
decimal TotaleAnnoPrecedente, List<CategoriaRiepilogoDto> Categorie)`.

### D5. DTO modalità

`ModalitaPagamentoDto` aggiunge `bool UtilizzabilePerEntrate`, calcolato per l'utente corrente
con `ModalitaPerEntrate` nella proiezione (elenco e dettaglio). Il frontend non deve ricostruire la
regola dagli intestatari dei conti. Campo aggiunto in coda: compatibile con i client esistenti.

### D6. Frontend

- `modelli.ts`: `EntrateAnno` (alias della forma di `SpeseAnno` senza `membri`),
  `ModalitaPagamento.utilizzabilePerEntrate`.
- `DashboardService.entrate(anno)`; la pagina carica le entrate insieme a spese e utenze.
- Pagina: riquadro "Entrate {anno}" accanto a "Uscite" con variazione (stesse funzioni di
  `calcoli.ts`) e card "Entrate mensili per categoria" con `app-grafico-barre`; `vuota()` diventa
  vero solo se uscite, bollette ed entrate sono tutte a 0.
- `movimento-modale`: `modalitaProposte` filtra per `utilizzabilePerEntrate` quando il tipo è
  Entrata (mantenendo la modalità già associata in modifica); al cambio di tipo verso Entrata, se
  la modalità scelta non è utilizzabile, la si svuota; la modalità proposta (predefinita o
  abituale) si applica solo se utilizzabile.
- La cache offline dei movimenti viene dal server, quindi è già filtrata.

### Tabelle

Nessuna tabella nuova o modificata; nessuna migration. Le query usano gli indici esistenti su
`Movimento(AbitazioneId, Data)`, `ModalitaPagamento.ContoId` e `IntestatarioConto(ContoId, UtenteId)`.

## Risks / Trade-offs

- [Sottoquery `EXISTS` per ogni entrata] → volumi di una famiglia (migliaia di righe l'anno);
  verificare con il test sull'SQL generato che resti una sola query.
- [Un membro che cambia gli intestatari di un conto può rendersi visibili le entrate altrui] →
  i conti sono gestiti da tutti i membri per la spec `conti`; accettato e documentato. Una
  protezione sulla modifica degli intestatari è un change separato.
- [Saldi dei conti e ricorrenze rivelano importi aggregati o attesi di altri] → fuori ambito per
  scelta; da valutare in un change successivo.
- [Un membro non vede più le entrate che aveva registrato sul conto di un altro prima del change] →
  comportamento voluto: la proprietà segue il conto, non l'autore.

## Migration Plan

Solo codice, nessuna migration: deploy API e PWA insieme. Rollback: ripristino della versione
precedente, nessun dato da correggere.
