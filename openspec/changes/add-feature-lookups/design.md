## Context

I moduli (`movimento-modale`, `bolletta-modale`, ecc.) usano `ion-select` con `ion-select-option` costruiti dagli elenchi passati come `input()` dalla pagina chiamante. Le modali di creazione delle anagrafiche esistono già (`CategoriaModaleComponent`, `ModalitaModaleComponent`, `FornitoreModaleComponent` (Utenza esclusa)), chiudono con ruolo `'salvato'` restituendo la voce, e i service (`FornitoriService.crea`, ecc.) aggiornano già la cache. Offline le anagrafiche richiedono il server (`add-offline`, `serve-connessione.ts`).

## Goals / Non-Goals

**Goals:** una sola implementazione riusabile dell'opzione «+ Nuovo…»; selezione automatica della nuova voce; nessuna perdita dei dati del modulo.
**Non-Goals:** nessuna modifica backend; niente creazione di utenti/membri; niente ricerca/autocomplete nei lookup.

## Decisions

1. **Direttiva/componente `LookupAnagrafica` in `shared/lookup-anagrafica/`** che avvolge `ion-select`, aggiunge l'opzione sentinella «+ Nuovo…» e, sulla scelta, apre la modale tramite `ModalController`. Alternativa scartata: duplicare la logica in ogni modale (9 moduli, ~20 campi).
2. **Sentinella**: valore speciale (`NUOVO = Symbol`/stringa `'__nuovo__'`) intercettato in `ionChange`; il controllo viene ripristinato al valore precedente prima di aprire la modale, così l'annullamento lascia il campo invariato.
3. **Elenchi locali ai moduli**: gli elenchi arrivano come `input()` dal chiamante e sono immutabili per la modale. Il lookup espone un'uscita `creata` con la nuova voce; il modulo ospite la aggiunge a un `signal` locale (es. `fornitoriLocali`) unito all'input nei `computed` già esistenti (`fornitoriProposti`, ecc.). Il service ha già aggiornato la cache, quindi le pagine al prossimo caricamento vedono la voce.
4. **Modali sovrapposte**: si apre una seconda modale Ionic sopra la prima (supportato nativamente); alla chiusura con ruolo `'salvato'` si imposta il valore del form control.
5. **Offline**: la scelta di «+ Nuovo…» usa `serveConnessione` (toast «Serve la connessione»), come le altre azioni su anagrafiche; l'opzione resta visibile.
6. **Interfaccia `interface="action-sheet"`/`popover`** invariata; l'opzione «+ Nuovo…» è l'ultima della lista, con icona `add`.
7. **Effetti collaterali esistenti** (es. `fornitoreToccato`, `categoriaScelta` che propone fornitore/modalità abituali): la selezione della nuova voce emette lo stesso `ionChange`, quindi trattata come scelta manuale dell'utente.

## Risks / Trade-offs

- [Modale categoria/utenza richiede a sua volta elenchi (fornitori, modalità)] → il lookup passa gli elenchi già disponibili al modulo ospite come `componentProps`.
- [Il valore sentinella finisce nel form] → ripristino immediato in `ionChange`, test dedicato.
- [Nesting di lookup: creare una categoria dalla modale ricorrenza, che a sua volta ha lookup] → le modali di creazione hanno già gli elenchi dal modulo ospite; il nesting è ammesso (modale su modale).

## Open Questions

Nessuna bloccante.
