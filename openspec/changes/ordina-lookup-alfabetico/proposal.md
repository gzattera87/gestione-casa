# Proposal

## Why

Nei campi di scelta delle anagrafiche (Categoria, Modalità di pagamento, Fornitore, Conto, Categoria utenza, Utenza) l'ordine delle voci oggi dipende dall'anagrafica: fornitori e categorie utenza sono per nome, categorie, modalità e conti seguono l'«ordine» manuale, le utenze mettono prima le attive. Con elenchi lunghi l'utente non sa dove cercare una voce scorrendo: un ordine alfabetico uniforme rende ogni lookup prevedibile.

## What Changes

- Tutti i campi di scelta di un'anagrafica (moduli, filtri, impostazioni) mostrano le voci in ordine alfabetico del testo visualizzato, senza distinguere maiuscole e accenti, sia con la casella di ricerca vuota sia con i risultati filtrati.
- Le voci speciali restano nella loro posizione: quelle senza una voce di anagrafica dietro («Nessuna», «Nessuno», «Tutte», «Tutti», «Tutte le utenze») in cima, «+ Nuovo…» in fondo.
- Una voce creata in linea compare al suo posto alfabetico.
- L'ordine manuale di categorie, modalità e conti resta valido per le pagine delle anagrafiche, i saldi e le altre viste che non sono campi di scelta.
- Fuori ambito: campi con valori fissi (Frequenza, Tipo…), campi che scelgono utenti/membri, selettore dell'abitazione. Nessuna modifica alle API.

## Capabilities

### New Capabilities
<!-- nessuna -->

### Modified Capabilities
- `lookup-anagrafiche`: il requisito «Ricerca testuale nei campi di scelta» sostituisce «nell'ordine abituale» con l'ordine alfabetico; nuovo requisito sull'ordine delle voci e sulla posizione delle voci speciali.
- `conti`: il requisito «Ordinamento dei conti» precisa che l'ordine scelto vale per elenco dei conti e saldi, mentre nei campi di scelta i conti sono in ordine alfabetico.

## Impact

- Frontend: `shared/lookup-ricerca/scelta-modale.component.ts` (ordinamento delle voci mostrate) e relativi test.
- Backend: nessuna modifica; gli endpoint continuano a restituire l'ordine attuale, usato dalle pagine delle anagrafiche.
- Nessuna migrazione dati, nessun impatto sull'offline (l'ordinamento avviene sul dispositivo sulle voci in cache).
