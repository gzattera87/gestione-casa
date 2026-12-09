## 1. Componente condiviso

- [x] 1.1 Creare `shared/lookup-nuovo/` (direttiva `ion-select[appLookupNuovo]`, opzione «+ Nuovo…» con sentinella, input `tipo` = fornitore|categoria|modalita, output `creata`)
- [x] 1.2 Aprire la modale di creazione corrispondente via `ModalController`, ripristinare il valore precedente all'annullamento, emettere la voce con ruolo `salvata`/`salvato`
- [x] 1.3 Offline la scelta di «+ Nuovo…» mostra «Serve la connessione» (`serve-connessione.ts`) e non apre nulla
- [x] 1.4 Test unitari: selezione sentinella, annullamento, salvataggio, offline

## 2. Adozione nei moduli

- [x] 2.1 `movimento-modale`: categoria, modalità, fornitore, destinazione giroconto (elenchi locali uniti all'input; rispettare `fornitoreToccato`)
- [x] 2.2 `pagamento-modale` (modalità)
- [x] 2.3 `ricorrenza-modale`: categoria, fornitore, modalità origine/destinazione
- [x] 2.4 `categoria-modale` (modalità, fornitore), `utenza-modale` (fornitore, modalità)
- [x] 2.5 Verificare che utenti/membri e filtri (bollette) restino `ion-select` normali

## 3. Verifica

- [x] 3.1 Test dei moduli principali (movimento, bolletta, ricorrenza) con creazione in linea
- [ ] 3.2 Prova manuale: nuovo fornitore da movimento senza perdere importo/data; prova offline
- [x] 3.3 Eseguire lint, test e build del frontend
