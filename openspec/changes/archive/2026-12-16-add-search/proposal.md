# Proposal

## Why

Fornitori, categorie e modalità crescono nel tempo, ma i campi che li propongono mostrano un elenco da scorrere per intero. Con qualche decina di voci trovare quella giusta, soprattutto dal telefono, è la parte più lenta dell'inserimento di un movimento.

## What Changes

- Toccando un campo che sceglie una voce di anagrafica si apre un **elenco con una casella di ricerca** in alto: scrivendo, restano solo le voci il cui nome contiene il testo.
- La ricerca **ignora maiuscole e accenti** ("caffe" trova "Caffè").
- Vale per tutti i campi che scelgono **Categoria, Fornitore, Modalità di pagamento, Conto, Categoria utenza e Utenza**, nei moduli, nei filtri degli elenchi, nella dashboard e nelle impostazioni Dare/Avere.
- L'opzione «+ Nuovo…», dove c'è già, **resta visibile anche durante la ricerca**: se la voce non esiste si crea da lì.
- Se nessuna voce corrisponde, l'elenco lo dice.
- L'elenco con ricerca **sostituisce** il menu a comparsa e il foglio di azioni usati oggi in questi campi.

Restano come sono i campi con valori fissi (Tipo, Frequenza, Unità del consumo, Anno, tempi di blocco e preavviso), quelli che scelgono persone (Titolare, Intestatari, Pagato da, Registrati da, regolamenti) e il selettore dell'abitazione: hanno poche voci e la ricerca aggiungerebbe solo un passaggio.

## Capabilities

### New Capabilities

Nessuna.

### Modified Capabilities

- `lookup-anagrafiche`: nuovi requisiti per la ricerca testuale nei campi di scelta, i campi che la offrono, la convivenza con «+ Nuovo…» e l'uso offline. I requisiti esistenti non cambiano.

## Impact

- **Frontend**: nuovo elenco con ricerca in `shared/`, applicato a 25 campi in 12 file (modali di movimento, ricorrenza, categoria, utenza, modalità, bolletta, pagamento e saldo; filtri di movimenti e bollette; dashboard; impostazioni Dare/Avere).
- **Test e2e**: cinque file scelgono categoria o modalità dal vecchio menu e vanno aggiornati (`offline`, `ricorrenze`, `ripartizione`, `soglie`, `dashboard`).
- **Backend, database, API**: nessuna modifica. La ricerca lavora sulle voci già caricate.
- **Dipendenze**: nessuna nuova.
