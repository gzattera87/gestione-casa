# Design

## Context

- I dati ci sono già tutti: `Movimento` (tipo, data, importo, `CategoriaId`,
  `CreatoDaUtenteId`), `Bolletta` (periodo dal–al, consumo, importo anche negativo,
  `UtenzaId`), `Utenza` (`UnitaMisura`), `Categoria` (nome, colore, icona, `Attiva`).
- `Casa.Domain.RipartizioneMensile.Calcola(bolletta)` ripartisce l'importo sui mesi
  in proporzione ai giorni, con l'ultima quota che assorbe l'arrotondamento.
  `Bolletta.CalcolaCostoUnitario` dà importo/consumo a 4 decimali.
- Gli endpoint dell'abitazione sono moduli `IModuloAbitazione` montati sotto
  `/api/v1/abitazioni/{abitazioneId:int}`, che passa da `MembroAbitazioneFilter`
  (non membro → 404). Il `CasaDbContext` filtra già per abitazione corrente con i
  query filter sulle entità `IDiAbitazione`.
- Indici utili esistenti: `Movimenti (AbitazioneId, Data DESC)`,
  `Bollette (UtenzaId, PeriodoDal)`, `Bollette (AbitazioneId, DataScadenza)`.
- Frontend: la scheda `tabs/dashboard` esiste con una pagina segnaposto
  (`dashboard/dashboard.page.*`). Nessuna libreria di grafici in `package.json`.
  I servizi usano `AbitazioneCorrenteService.urlApi(...)` e `firstValueFrom`.

## Goals / Non-Goals

**Goals:**
- Statistiche calcolate al volo, con poche query aggregate per richiesta.
- Nessuna modifica a schema, entità o migrazioni.
- Grafici leggibili su telefono, in tema chiaro e scuro, senza appesantire l'avvio
  della PWA.

**Non-Goals:**
- Tabelle di aggregati precalcolati o cache: con i volumi di una casa (migliaia di
  movimenti, decine di bollette l'anno) la query diretta basta.
- Ripartizione dei debiti tra membri (sarà `add-ripartizione-spese`): qui "spesa per
  membro" è solo chi ha registrato le uscite.
- Filtri per modalità di pagamento, drill-down dai grafici ai movimenti, esportazioni.
- Entrate e saldo nella dashboard (già nell'elenco mensile dei Movimenti).

## Decisions

### D1. Tre endpoint di sola lettura, non uno solo

Nuovo modulo `Casa.Api/Dashboard/DashboardEndpoints.cs`, tag "Dashboard":

| Metodo | Path (sotto `/api/v1/abitazioni/{abitazioneId}`) | Query | Risposta |
|---|---|---|---|
| GET | `/dashboard/spese` | `anno?` (default anno corrente, 2000–2100) | `SpeseAnnoDto` |
| GET | `/dashboard/utenze` | `anno?` (come sopra) | `UtenzeAnnoDto` |
| GET | `/dashboard/costi-unitari` | `dal?`, `al?` in formato `yyyy-MM` (default: ultimi 24 mesi fino al mese corrente) | `CostiUnitariDto` |

Errori: parametri non validi → 400 `ValidationProblem` (via `Problemi.NonValido`,
come in `MovimentiEndpoints`); non membro → 404 dal filtro di gruppo.

DTO (JSON camelCase):

```
SpeseAnnoDto(int Anno, List<MeseSpesaDto> Mesi, decimal Totale, decimal TotaleAnnoPrecedente,
             List<CategoriaRiepilogoDto> Categorie, List<SpesaMembroDto> Membri)
MeseSpesaDto(int Mese, decimal Totale, decimal TotaleAnnoPrecedente, List<ImportoCategoriaDto> Categorie)
ImportoCategoriaDto(int CategoriaId, decimal Importo)
CategoriaRiepilogoDto(int Id, string Nome, string? Colore, string? Icona, bool Attiva, decimal Totale)
SpesaMembroDto(int UtenteId, string Nome, bool MembroAttuale, decimal Totale)

UtenzeAnnoDto(int Anno, List<MeseUtenzeDto> Mesi, decimal Totale, decimal TotaleAnnoPrecedente,
              List<UtenzaRiepilogoDto> Utenze)
MeseUtenzeDto(int Mese, decimal Totale, decimal TotaleAnnoPrecedente, List<ImportoUtenzaDto> Utenze)
ImportoUtenzaDto(int UtenzaId, decimal Importo)
UtenzaRiepilogoDto(int Id, string Nome, TipoUtenza Tipo, bool Attiva, decimal Totale)

CostiUnitariDto(string Dal, string Al, List<SerieCostoUnitarioDto> Serie)
SerieCostoUnitarioDto(int UtenzaId, string Nome, TipoUtenza Tipo, UnitaMisura UnitaMisura,
                      List<PuntoCostoUnitarioDto> Punti)
PuntoCostoUnitarioDto(int BollettaId, DateOnly PeriodoDal, DateOnly PeriodoAl,
                      decimal Consumo, decimal Importo, decimal CostoUnitario)
```

`Mesi` ha sempre 12 elementi (1–12). Le categorie/utenze sono dichiarate una volta
in `Categorie`/`Utenze` (nome, colore) e i mesi portano solo gli Id: risposta compatta.
`Membri` sta in `/spese` perché usa la stessa query sulle uscite dell'anno.

*Alternative*: un unico `/dashboard?anno=` (una sola chiamata, ma il costo unitario
ha un intervallo diverso dall'anno e il payload cresce); un endpoint per ogni grafico
(più round-trip per aprire la pagina). Tre endpoint seguono i tre insiemi di dati.

### D2. Spese: aggregazione in SQL per (anno, mese, categoria)

Una query sui movimenti `Tipo == Uscita` con `Data` tra 1/1 dell'anno precedente e
31/12 dell'anno, `GroupBy(Year, Month, CategoriaId).Sum(Importo)`: Npgsql la traduce
in `date_part` + `GROUP BY` e usa l'indice `(AbitazioneId, Data)`. Il dettaglio per
categoria si costruisce solo per l'anno scelto; per l'anno precedente basta il totale
mensile. Una seconda query raggruppa le uscite dell'anno per `CreatoDaUtenteId`, con
join su `Utente` (nome = `NomeVisualizzato` ?? `Email`) e `MembroAttuale` = esiste
`MembroAbitazione` per quell'utente e quell'abitazione. Le categorie del riepilogo
sono lette senza filtro `Attiva`, limitate agli Id comparsi.

Criterio di **cassa**: la bolletta pagata conta nel mese del pagamento, tramite il
movimento nella categoria di sistema "Utenze". Il costo utenze per competenza (D3) è
una vista distinta: le due sezioni non si sommano.

### D3. Utenze: ripartizione in memoria con `RipartizioneMensile`

La ripartizione proporzionale ai giorni non è esprimibile in modo semplice in LINQ
traducibile, e le bollette di un'abitazione in due anni sono poche decine. Si leggono
le bollette con `PeriodoAl >= 1/1/(anno-1)` e `PeriodoDal <= 31/12/anno` (proiezione
di soli Id, UtenzaId, periodo, importo), si applica `RipartizioneMensile.Calcola`
a ciascuna e si sommano le quote che cadono in `anno` (dettaglio per utenza) o in
`anno-1` (solo totale). Tutte le bollette contano, pagate o no; gli importi negativi
riducono il mese. Usare la stessa funzione già testata garantisce che la somma delle
quote coincida con l'importo della bolletta.

*Alternativa*: SQL con `generate_series` sui mesi e calcolo dei giorni: più veloce
su grandi volumi, ma duplica la logica di arrotondamento di `RipartizioneMensile`.

### D4. Costo unitario: un punto per bolletta, nessuna media mensile

Bollette con `Consumo > 0`, `Importo > 0`, utenza con `UnitaMisura != Nessuna` e
`PeriodoAl` nell'intervallo `[dal 1° giorno, al ultimo giorno]`, ordinate per
`UtenzaId, PeriodoDal`. Il costo è `Bolletta.CalcolaCostoUnitario`. Le serie sono per
utenza (non per tipo), così due contatori luce restano distinti; l'app raggruppa per
unità di misura in un grafico per unità.

*Alternativa*: ripartire anche il consumo per mese e calcolare €/unità mensile. Più
liscio ma inventa un dato: il prezzo reale è per bolletta. Escludere i conguagli a
credito evita punti negativi privi di significato.

### D5. Frontend: pagina con signals

- `dashboard/dashboard.service.ts`: `spese(anno)`, `utenze(anno)`, `costiUnitari(dal?, al?)`.
- `dashboard/dashboard.page.ts`: signals `anno`, `spese`, `utenze`, `costi`, `caricamento`,
  `errore`; un `effect` ricarica le tre chiamate in parallelo (`Promise.all`) quando
  cambiano `anno` o l'abitazione corrente. Selettore anno con frecce ‹ › (non oltre
  l'anno corrente). Pull-to-refresh come nelle altre schede.
- Sezioni (`ion-card`): riepilogo (totale uscite anno, variazione % sull'anno precedente,
  costo utenze anno); "Spesa mensile per categoria" (barre impilate per mese, legenda
  con le prime 6 categorie dell'anno + "Altro"); "Utenze per mese" (barre per mese
  dell'anno con una linea/tacca per l'anno precedente); "Costo unitario" (una linea
  per utenza, un grafico per unità di misura); "Spesa per membro" (`ion-list` con
  barra orizzontale proporzionale, ex membri in grigio).
- Funzioni pure in `dashboard/calcoli.ts` (variazione percentuale, raggruppamento
  "Altro", raggruppamento delle serie per unità di misura), testate a parte.

### D6. Grafici con Chart.js dietro un involucro nostro

- Dipendenza `chart.js` (v4), **senza `ng2-charts`**: quel wrapper tende a seguire in
  ritardo le major di Angular e ci legherebbe ai suoi tempi di aggiornamento.
- Componenti in `shared/grafici/`: `grafico-barre.component` (barre impilate per mese
  + serie di confronto opzionale) e `grafico-linee.component` (una linea per serie).
  Hanno input in termini nostri (`etichette`, `serie: { nome, valori, colore? }[]`,
  `confronto?`, `unita?`) e non espongono tipi di Chart.js: il resto dell'app non sa
  quale libreria disegna, e sostituirla tocca solo questi due componenti.
- Ogni componente ha un `<canvas>`; in `afterNextRender` crea il `Chart`, un `effect`
  sugli input chiama `chart.update()` con la nuova configurazione, `DestroyRef`
  chiama `chart.destroy()`.
- La configurazione si costruisce con funzioni pure (`shared/grafici/config-barre.ts`,
  `config-linee.ts`) che ricevono input e colori del tema e restituiscono la
  `ChartConfiguration`. Sono queste a essere testate con Vitest: sotto jsdom il canvas
  non disegna, il disegno reale lo verifica l'e2e.
- **Registrazione selettiva** in `shared/grafici/chart-setup.ts`: solo `BarController`,
  `BarElement`, `LineController`, `LineElement`, `PointElement`, `CategoryScale`,
  `LinearScale`, `Legend`, `Tooltip`, `Filler` (non `registerables`), per il
  tree-shaking.
- **Asse X a categorie** (etichette dei mesi; per il costo unitario l'etichetta del
  periodo, es. "nov–dic 26"), non l'asse `time`: niente adattatore di date come
  dipendenza in più. I punti del costo unitario sono pochi e in ordine, la spaziatura
  uniforme è accettabile.
- **Peso**: Chart.js è importato solo da `shared/grafici/`, usato solo dalla pagina
  Dashboard, che è caricata lazy dalla rotta `tabs/dashboard`: il chunk entra solo
  aprendo quella scheda, il bundle iniziale della PWA non cambia. Il budget di
  `angular.json` resta invariato e fa da controllo.
- **Tema**: colori di testo, griglia e assi letti dalle variabili CSS Ionic
  (`--ion-text-color`, `--ion-color-medium`...) con `getComputedStyle` e ripassati
  alla configurazione al cambio di `prefers-color-scheme`. Colori delle serie: quello
  della categoria quando presente, altrimenti una palette fissa.
- **Formati**: tooltip e tick con `Intl.NumberFormat('it-IT')` (€ a 2 decimali,
  costo unitario a 4); tick dei mesi a una lettera sotto i 400 px (`autoSkip` +
  callback). Animazioni disattivate con `prefers-reduced-motion`.
- **Accessibilità**: il canvas è vuoto per gli screen reader, quindi `role="img"` e
  `aria-label` con un riepilogo testuale (totale, mese massimo) e una tabella dati
  visivamente nascosta con gli stessi valori.

*Alternative*: SVG disegnato a mano (nessuna dipendenza, ma assi, scale, etichette,
tooltip e responsive restano codice nostro da mantenere per sempre); `ng2-charts`
(meno codice di integrazione, ma vincola gli aggiornamenti di Angular al wrapper).

## Risks / Trade-offs

- [Le due viste delle utenze (cassa in "Spesa per categoria", competenza in "Utenze
  per mese") danno numeri diversi per lo stesso mese] → Titoli e sottotitoli espliciti
  ("per data di pagamento" / "per periodo di consumo"); scenario in spec.
- [La spesa per membro misura chi registra, non chi paga davvero] → Etichetta
  "Uscite registrate da"; la ripartizione vera è rimandata ad `add-ripartizione-spese`.
- [Ripartizione in memoria lenta con molti dati] → Limitata a due anni di bollette di
  una sola abitazione; se crescesse, si passa a SQL (D3, alternativa).
- [Fuso orario sull'anno predefinito] → Si usa `TimeProvider` in UTC come
  `MovimentiEndpoints`; lo scarto è al più qualche ora a Capodanno, e il client passa
  comunque l'anno esplicito.
- [Etichette che si sovrappongono su schermi stretti] → Tick dei mesi a una lettera
  sotto i 400 px e `autoSkip`; screenshot e2e a 360 px.
- [Dipendenza esterna: major future di Chart.js con API cambiate] → Chart.js è usato
  solo nelle funzioni di configurazione e nei due componenti di `shared/grafici/`;
  versione fissata in `package.json` e aggiornata a mano.
- [Canvas non testabile sotto jsdom] → Logica nelle funzioni di configurazione pure,
  testate con Vitest; il rendering si verifica con Playwright.
- [Chunk della dashboard più pesante (~60–70 kB gzip)] → Solo nella rotta lazy;
  registrazione selettiva dei componenti; budget di build come controllo.

## Migration Plan

Solo codice nuovo, nessuna migrazione. Deploy normale di API e PWA; il rollback è il
deploy della versione precedente. La PWA vecchia non chiama i nuovi endpoint, la
nuova richiede l'API aggiornata: si rilascia prima l'API, come di consueto.
