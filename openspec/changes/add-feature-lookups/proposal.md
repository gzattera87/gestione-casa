## Why

Compilando un movimento, una bolletta o una ricorrenza, se la voce di anagrafica che serve (es. un fornitore) non esiste ancora bisogna annullare il modulo, andare nella sezione Anagrafiche, crearla e rifare tutto da capo. Si perde il lavoro già fatto e si scoraggia l'uso delle anagrafiche.

## What Changes

- In ogni campo di scelta che propone una voce di anagrafica (Fornitore, Categoria, Modalità di pagamento) compare l'opzione **«+ Nuovo…»**.
- Scegliendola si apre la stessa modale di creazione già usata nella sezione Anagrafiche, **sopra** il modulo in corso; al salvataggio la nuova voce viene aggiunta all'elenco e **selezionata automaticamente** nel campo, senza perdere quanto già inserito.
- Annullando la modale il campo torna al valore precedente.
- Offline la voce «+ Nuovo…» non è disponibile (le anagrafiche richiedono il server, come da `add-offline`).
- Fuori ambito: Utenza (si sceglie solo in bolletta e ricorrenza), Utenti/membri (Titolare, Partecipanti, Da/A chi) — si aggiungono tramite invito, non sono anagrafiche creabili al volo; liste fisse (tipo, frequenza, anno).

## Capabilities

### New Capabilities
- `lookup-anagrafiche`: comportamento comune dei campi di scelta di anagrafiche, con creazione di una nuova voce in linea.

### Modified Capabilities
<!-- nessun requisito esistente cambia: le modali di creazione restano invariate -->

## Impact

- Frontend (`frontend/src/app`): nuovo componente/direttiva condivisa in `shared/` per il campo di lookup; adozione in `movimenti/movimento-modale`, `bollette/pagamento-modale`, `anagrafiche/{categoria,modalita,utenza,ricorrenza}-modale` (solo i campi categoria, modalità, fornitore).
- Riuso di `CategoriaModale`, `ModalitaModale`, `UtenzaModale`, `FornitoreModale` e dei relativi service (che già aggiornano la cache).
- Nessuna modifica a backend, API o database.
