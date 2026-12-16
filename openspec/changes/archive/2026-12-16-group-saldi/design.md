# Design

## Context

Una voce è saldata ⇔ `VoceDareAvere.MovimentoId IS NOT NULL`; data e modalità del saldo si leggono dal movimento, che non si tocca dalla scheda Movimenti. La FK sta quindi già dal lato giusto per un gruppo: basta che più voci puntino allo stesso movimento. Lo impediscono solo due indici UNIQUE (`IX_VoceDareAvere_MovimentoId` e `IX_VoceDareAvere_AbitazioneId_MovimentoId`, creati da `AddDareAvere`) e la navigazione uno-a-uno `Movimento.VoceDareAvere`.

`DareAvereEndpoints.Salda` legge la voce prima della transazione e senza blocchi: due richieste contemporanee sulla stessa voce possono lasciare un movimento orfano. Con i gruppi il rischio cresce, perché l'importo del movimento dipende da più righe.

## Goals / Non-Goals

**Goals:**
- Mantenere l'invariante: *importo del movimento = somma delle voci collegate*, anche con richieste contemporanee.
- Un solo percorso di codice per saldo singolo e raggruppato.

**Non-Goals:**
- Compensazione tra debiti e crediti, controparti diverse, saldi parziali di una voce.
- Aggiungere una voce a un pagamento già registrato (si annulla il gruppo e si rifà).
- Uso offline: la sezione continua a richiedere la connessione.

## Decisions

### D1. Il gruppo è il movimento: nessuna tabella nuova

| Elemento di `VoceDareAvere` | Oggi | Dopo |
|---|---|---|
| `MovimentoId` | `int` NULL | invariata |
| FK `(AbitazioneId, MovimentoId)` → `Movimento(AbitazioneId, Id)` NO ACTION | uno-a-uno | molti-a-uno, stesso nome |
| `IX_VoceDareAvere_AbitazioneId_MovimentoId` | UNIQUE | non univoco |
| `IX_VoceDareAvere_MovimentoId` | UNIQUE, filtrato `IS NOT NULL` | eliminato: coperto dal precedente, ogni query filtra per abitazione |

Le altre colonne, i CHECK (`Tipo`, `Controparte`, `Importo > 0`) e `IX_VoceDareAvere_AbitazioneId_CreatoDaUtenteId_Data` non cambiano. `Movimento` resta com'è in tabella (`Importo numeric(12,2)`, `Descrizione varchar(200)`); la navigazione diventa `List<VoceDareAvere> VociDareAvere`.

Alternativa scartata: tabella `SaldoDareAvere` con le voci collegate. Duplicherebbe data, modalità e totale, già nel movimento. Tipo e controparte uguali nel gruppo sono verificati in API: un vincolo a database richiederebbe un trigger.

### D2. Costruzione e ricalcolo nel dominio

- `VoceDareAvere.CreaMovimento(...)` diventa un metodo statico che accetta l'insieme delle voci: tipo dal tipo comune, importo = somma, descrizione secondo la spec (voci ordinate per `Data`, poi `Id`; troncata a 200). Con una voce il risultato è identico a oggi.
- Nuovo metodo che riallinea un movimento esistente alle voci rimaste: ricalcola `Importo` e `Descrizione`. Se il movimento ha divisione Personale aggiorna anche l'importo della sua unica quota.

La quota si aggiorna direttamente invece di richiamare `RipartizioneMovimenti.ApplicaAsync`, che applicherebbe le impostazioni **di oggi**: se nel frattempo la ripartizione è stata spenta o la sua data spostata, il movimento cambierebbe pagatore e divisione solo per aver tolto una voce. L'importo si ricalcola dalle voci rimaste, non per sottrazione, così non accumula errori.

### D3. Blocco delle righe

Saldo, annullamento, eliminazione e modifica aprono la transazione **prima** di leggere, poi bloccano con `SELECT … FOR UPDATE` come `GestioneMembri`, e ricontrollano lo stato dopo il blocco:

1. le voci della richiesta, filtrate per abitazione e proprietario, in ordine di `Id`;
2. per annullamento ed eliminazione di una voce saldata, tutte le voci dello stesso movimento. Per evitare deadlock si legge prima `MovimentoId` senza blocco, poi si bloccano insieme, in ordine di `Id`, la voce e quelle con quel `MovimentoId`; se dopo il blocco la voce ha un altro `MovimentoId`, si risponde 409.

Ordine unico per `Id` = nessun deadlock tra richieste sugli stessi gruppi. Alternativa scartata: token di concorrenza ottimistica; richiederebbe una colonna nuova e non coprirebbe il ricalcolo della somma.

### D4. Endpoint

Sotto `/api/v1/abitazioni/{abitazioneId}/dare-avere`, filtro membro dell'abitazione invariato.

| Metodo | Path | Request | Response |
|---|---|---|---|
| POST | `/saldi` | `SaldoGruppoRichiesta { vociIds: int[], data, modalitaPagamentoId }` | 200 `SaldoGruppoDto { voci: VoceDareAvereDto[], avvisiSoglia }` / 400 / 404 / 409 |
| POST | `/{id}/saldo` | invariata | invariata |
| DELETE | `/{id}/saldo` `?ambito=gruppo\|voce` (default `gruppo`) | — | 200 `VoceDareAvereDto` / 400 (ambito non valido) / 404 / 409 |
| DELETE | `/{id}` | — | 204 / 404 |

`VoceDareAvereDto` riceve `vociNelSaldo: int` (0 se aperta, 1 se saldata da sola) e `importoSaldo: decimal?` (importo del movimento, null se aperta).

- Ordine dei controlli di `/saldi`: forma (FluentValidation: 1–100 Id, distinti, data, modalità) → una voce mancante o altrui 404 → una già saldata 409 → tipo o controparte diversi 400 → somma oltre `numeric(12,2)` 400 → categoria 409 → modalità 400.
- `/{id}/saldo` e `/saldi` chiamano la stessa funzione interna: il saldo singolo è un gruppo di uno. La rotta singola resta per le PWA già installate.
- Default `ambito=gruppo`: corrisponde a ciò che un client non aggiornato promette all'utente («Il movimento collegato verrà eliminato»). La nuova app lo indica sempre per le voci raggruppate.
- Con `ambito=voce` sull'ultima voce il movimento si elimina, come con `gruppo`.
- Gli avvisi di soglia si calcolano una volta, sul movimento unico.

In `MovimentiEndpoints`, `DiVoceDareAvereAsync` e `daDareAvere` passano da `VoceDareAvere != null` a `VociDareAvere.Any()`. Il contratto non cambia.

### D5. Frontend

- **Selezione** in `dare-avere.page`: pulsante «Seleziona» nell'intestazione, visibile con filtro Aperte e almeno due voci. In selezione le righe mostrano una `ion-checkbox`, il tocco seleziona invece di aprire la modifica, gli scorrimenti sono disattivati e il pulsante «+» è nascosto. Un `ion-footer` mostra «N voci · totale» con «Annulla» e «Salda» (attivo da una voce in su).
- Stato: un signal con l'insieme degli Id, come in `importazione.page`; totale e voci selezionabili sono `computed`. Il confronto della controparte ignora le maiuscole, come il server. Dopo ogni ricarica si tolgono gli Id non più presenti. La selezione si azzera a cambio filtro, cambio abitazione e saldo riuscito.
- **`saldo-modale`**: l'input `voce` diventa `voci`. Con più voci riepiloga l'elenco e il totale. Con una usa la rotta singola, con più di una `/saldi`.
- **Voci saldate**: se `vociNelSaldo > 1`, riga «Pagata con altre N voci · totale X».
- **Annulla saldo**: se `vociNelSaldo > 1`, alert con «No», «Solo questa voce» e «Tutto il gruppo»; altrimenti la conferma di oggi.
- **Elimina**: se `vociNelSaldo > 1`, il messaggio spiega che il movimento verrà ridotto e che le altre voci restano saldate.

Alternativa scartata: selezione con pressione lunga. È poco scopribile e si confonde con lo scorrimento già usato sulle righe.

## Risks / Trade-offs

- [Senza indice UNIQUE il database non impedisce più due voci scollegate sullo stesso movimento] → l'unico punto che assegna `MovimentoId` è la funzione di saldo, coperta da test.
- [Il ricalcolo modifica un movimento passato, e con esso saldi e dashboard] → è ciò che l'utente sceglie con «Solo questa voce»; l'alert dice che l'importo verrà ridotto.
- [Descrizioni lunghe troncate a 200 caratteri] → accettato: il dettaglio resta nelle voci.
- [L'utente non capisce perché alcune voci non si selezionano] → nota nella barra di selezione: «Solo voci dello stesso tipo e della stessa controparte».

## Migration Plan

1. Migration EF Core `AddSaldoRaggruppato`: elimina i due indici UNIQUE e crea quello non univoco su `(AbitazioneId, MovimentoId)`. Nessun dato cambia.
2. Deploy dell'API, poi della PWA: le modifiche al contratto sono additive.
3. Rollback: `Down` ricrea gli indici UNIQUE e **fallisce se esistono gruppi**. In quel caso si torna alla versione precedente della PWA lasciando API e schema aggiornati, oppure si annullano prima i saldi raggruppati.
