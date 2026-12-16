# Tasks

Nessun task Backend: API e database non cambiano.

## 1. Frontend - Elenco con ricerca

- [x] 1.1 Creare `shared/testo.ts` con il confronto che ignora maiuscole, accenti e spazi esterni; verificare con uno spec ("caffe" trova "Caffè", testo vuoto trova tutto)
- [x] 1.2 Creare `SceltaModaleComponent` in `shared/lookup-ricerca/` (titolo, ricerca, voce corrente selezionata, «+ Nuovo…» sempre visibile, messaggio senza risultati, fuoco solo con puntatore preciso); verificare con uno spec per ciascun comportamento
- [x] 1.3 Creare la direttiva `appLookupRicerca` come da design (click intercettato, voci lette dalle opzioni, scelta applicata con `ionChange` dopo la chiusura); verificare con uno spec su form control, `[value]` + `(ionChange)`, annullamento, stessa voce, campo disabilitato e doppio click
- [x] 1.4 Verificare la convivenza con `appLookupNuovo` in uno spec con entrambe le direttive: «+ Nuovo…» apre la creazione a elenco chiuso, salva e seleziona; annullando, il valore resta quello di prima

## 2. Frontend - Applicazione ai campi

Per ogni campo: aggiungere la direttiva, togliere `interface` e verificare nello spec del componente che la direttiva sia attiva.

- [x] 2.1 Modale movimento (categoria, modalità, fornitore, destinazione); verificare anche che scegliere la categoria proponga ancora modalità e fornitore abituali
- [x] 2.2 Modale ricorrenza (utenza, categoria, fornitore, modalità, destinazione)
- [x] 2.3 Modali categoria (modalità e fornitore abituali), utenza (categoria, fornitore, modalità) e modalità di pagamento (conto); verificare anche che Tipo, Unità e Titolare restino senza ricerca
- [x] 2.4 Modali bolletta (utenza), pagamento (modalità) e saldo dare/avere (modalità)
- [x] 2.5 Filtri movimenti (categoria, modalità, fornitore) e filtro Utenza delle bollette; creare lo spec dei filtri movimenti, che oggi manca
- [x] 2.6 Filtro categoria della dashboard e impostazioni Dare/Avere (debiti, crediti)

## 3. Test

- [x] 3.1 Creare in `e2e/` un helper che apre un campo, cerca e sceglie una voce, e usarlo in `offline`, `ricorrenze`, `ripartizione`, `soglie` e `dashboard`; verificare che i cinque file passino
- [x] 3.2 Aggiungere un e2e che dal modulo movimento apre un campo da tastiera, cerca senza accenti, sceglie, poi cerca una voce inesistente e trova «+ Nuovo…»; verificare che passi
- [x] 3.3 Aggiungere all'e2e `offline` la ricerca di una categoria senza rete; verificare che passi
- [x] 3.4 Eseguire `npm run lint` e `npm test` in `frontend/` e verificare che passino per intero
