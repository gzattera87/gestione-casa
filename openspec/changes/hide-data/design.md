# Design

## Context

- `Categoria` (tabella `Categorie`) ha già due proprietà "di comodo" che l'app usa nel modulo del
  movimento: modalità abituale e fornitore abituale. Il flag nuovo segue lo stesso schema: una
  colonna sulla categoria, un campo in `CategoriaDto` e in `CategoriaRichiesta`, un controllo nel
  modulo della categoria.
- Tutti i movimenti che l'API restituisce, sia l'elenco mensile sia il singolo movimento in
  creazione, modifica e lettura, passano da un'unica proiezione `MovimentoDto` in
  `MovimentiEndpoints.cs`.
- `MovimentiPage` carica già tutte le categorie, anche quelle disattivate, nel signal `categorie`,
  e ha la mappa `categoriePerId`. Implementa solo `ViewWillEnter`.
- L'elenco del mese è salvato offline (`CacheDatiService`) così come arriva dal server. I
  movimenti in coda (`CodaMovimentiService`) hanno solo la richiesta (`categoriaId`) e
  un'anteprima.

## Goals / Non-Goals

**Goals:**
- Un solo punto di verità per decidere se un movimento è nascosto: la categoria, letta al momento
  della risposta.
- Un mascheramento che non dipenda dal caricamento delle categorie nel client: se le categorie
  non si caricano, gli importi restano comunque nascosti.

**Non-Goals:**
- Non è una misura di sicurezza dei dati: l'importo viaggia sempre in chiaro nella risposta, e
  ogni membro dell'abitazione può vederlo. Non c'è un mascheramento per singolo membro.
- Nessun mascheramento fuori dall'elenco della scheda Movimenti: totali del mese, dashboard,
  bollette, ricorrenze, ripartizione e toast delle soglie restano invariati.
- Nessuna preferenza "mostra sempre" che resti salvata tra le sessioni.

## Decisions

### D1. Colonna `Categorie.ImportoNascosto`

| Colonna | Tipo | Vincoli |
|---|---|---|
| `ImportoNascosto` | `boolean` | `NOT NULL`, `DEFAULT false` |

- Configurazione EF: `builder.Property(c => c.ImportoNascosto).HasDefaultValue(false)`, come
  per `DiSistema`.
- Migration `AddImportoNascostoCategoria`: `AddColumn` con `defaultValue: false`, così le righe
  esistenti, comprese le categorie di sistema, partono da falso. `Down` elimina la colonna.
  Nessun indice: il valore si legge solo per join dal movimento.
- Le categorie iniziali create con una nuova abitazione restano a falso.

### D2. API delle categorie

Endpoint invariati, cambia solo il payload:

| Metodo | Path | Request | Response |
|---|---|---|---|
| GET | `/api/v1/abitazioni/{abitazioneId}/categorie` | — | `CategoriaDto[]` con `importoNascosto: bool` |
| POST | `/api/v1/abitazioni/{abitazioneId}/categorie` | `CategoriaRichiesta` con `importoNascosto?: bool` (default `false`) | 201 `CategoriaDto` |
| PUT | `/api/v1/abitazioni/{abitazioneId}/categorie/{id}` | come POST | 200 `CategoriaDto` |

- `CategoriaRichiesta` riceve il nuovo parametro facoltativo `bool ImportoNascosto = false`, in
  coda come `FornitoreId`, così i client attuali restano compatibili.
- Nessuna validazione aggiuntiva: il flag vale anche per le categorie di sistema.
- In modifica il valore omesso vale `false`, come per gli altri campi facoltativi della richiesta
  (la PUT sostituisce tutta la categoria).
- Isolamento invariato: categoria di un'altra abitazione o utente non membro → 404.

### D3. `MovimentoDto.ImportoNascosto` calcolato dalla categoria

- Nuovo parametro `bool ImportoNascosto = false` in coda a `MovimentoDto`.
- Nella proiezione vale `x.Categoria != null && x.Categoria.ImportoNascosto`. I giroconti, senza
  categoria, valgono quindi falso.
- Lo ricevono tutti gli endpoint che restituiscono movimenti:
  - `GET .../movimenti?anno&mese` (elenco mensile);
  - `GET .../movimenti/{id}`;
  - `POST` e `PUT .../movimenti`.
- Endpoint e request dei movimenti sono invariati, e il campo non si può scrivere.
- **Alternativa scartata: calcolarlo nel client con `categoriePerId`.** Se la lettura delle
  categorie fallisce, o la cache è vuota, gli importi comparirebbero in chiaro. Con il server
  l'elenco porta con sé l'informazione e funziona anche offline, perché il mese salvato contiene
  il flag.
- **Alternativa scartata: salvare il flag sul movimento.** Il valore resterebbe congelato al
  momento della registrazione, mentre la spec chiede che segua l'impostazione attuale della
  categoria.

### D4. Mascheramento nell'elenco di `MovimentiPage`

- Stato: `readonly mostrati = signal<ReadonlySet<string>>(new Set())`. La chiave è `m:<id>` per i
  movimenti del server e `c:<chiaveClient>` per quelli in coda.
- `mostraOnasconde(chiave, evento)` chiama `evento.stopPropagation()`, così non apre il dettaglio,
  e aggiunge o toglie la chiave dall'insieme.
- Nascosto:
  - per un movimento del server vale `m.importoNascosto === true`;
  - per un movimento in coda vale `categoriePerId().get(op.richiesta.categoriaId)?.importoNascosto === true`.
    In coda il server non c'è ancora: si usa la categoria salvata, che `CacheDatiService` ha in
    locale.
- Template: nella `ion-note.importo`, se la riga è nascosta e non mostrata, compaiono il segno e
  `••••` invece di `currency`. Accanto c'è un `ion-button` con `fill="clear"` e
  `class="mostra-importo"`, icona `eye-outline` / `eye-off-outline` e `aria-label` "Mostra
  importo" / "Nascondi importo". Il pulsante esiste solo sulle righe nascoste.
- Si torna a nascondere in `ionViewWillLeave`, aggiungendo `ViewWillLeave` alla pagina, e al
  cambio di mese o di abitazione, svuotando l'insieme.
- Il dettaglio (`MovimentoModaleComponent`) non cambia: riceve il `Movimento` e mostra sempre
  l'importo nel campo.
- **Alternativa scartata: un solo pulsante nell'header.** L'utente ha scelto il pulsante per
  riga.

### D5. Modulo della categoria

- `CategoriaModaleComponent` riceve il controllo `importoNascosto` (boolean), inizializzato dalla
  categoria in modifica e falso in creazione.
- `ion-toggle` "Nascondi importo nell'elenco movimenti" (classe `importo-nascosto`), sotto il
  fornitore abituale, per entrambi i tipi di categoria.
- La richiesta invia sempre `importoNascosto`.

## Risks / Trade-offs

- **Mesi salvati offline prima dell'aggiornamento**: non hanno `importoNascosto`, quindi
  mostrano gli importi finché il mese non viene riletto online. → Si accetta: alla prima apertura
  online il mese si rilegge comunque, e il flag nasce spento su tutte le categorie, per cui
  all'installazione non c'è nulla da nascondere.
- **Cambio del flag mentre si è offline**: le categorie si modificano solo online
  (`serveConnessione`), quindi il problema non si presenta.
- **Il totale del mese permette di risalire a un importo nascosto** quando è l'unico movimento
  del suo tipo. → È voluto: l'utente ha scelto di lasciare i totali invariati, e la spec lo
  dichiara.
- **Toccare il pulsante apre anche la riga**: `ion-item` ha `[button]="true"`. → Con
  `stopPropagation` sul click del pulsante la riga non si apre, e un test della pagina lo
  verifica.

## Migration Plan

1. Deploy del backend: la pipeline applica la migration `AddImportoNascostoCategoria` prima del
   rilascio. La colonna ha un default, quindi la versione precedente dell'API resta compatibile.
2. Deploy del frontend.
3. Rollback: si torna alla versione precedente. Per eliminare la colonna si esegue il `Down`
   della migration, perdendo solo i flag impostati.
