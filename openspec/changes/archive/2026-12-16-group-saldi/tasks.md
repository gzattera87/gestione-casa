# Tasks

## 1. Backend – Modello dati e migration

- [x] 1.1 Sostituire `Movimento.VoceDareAvere` con `List<VoceDareAvere> VociDareAvere`, adattare `VoceDareAvereConfigurazione` (molti-a-uno, indice `(AbitazioneId, MovimentoId)` non univoco, via l'indice su `MovimentoId`) e `MovimentiEndpoints` (`VociDareAvere.Any()`); verificare che la solution compili e che i test sul movimento collegato passino
- [x] 1.2 Generare la migration `AddSaldoRaggruppato` e aggiungere in `tests/Migrazioni` un test su PostgreSQL: dopo la migration due voci possono avere lo stesso `MovimentoId`, le voci già saldate restano collegate e il ritorno alla precedente riesce senza gruppi
- [x] 1.3 Rendere `VoceDareAvere.CreaMovimento` capace di accettare più voci (D2); estendere `MovimentoDiSaldoTests` con somma, descrizioni unite in ordine di data, voci senza descrizione, troncamento a 200 e caso a una voce invariato
- [x] 1.4 Aggiungere il metodo di dominio che riallinea il movimento alle voci rimaste (importo, descrizione, quota Personale) con test unitari, incluso il movimento senza divisione

## 2. Backend – Saldo raggruppato

- [x] 2.1 Estrarre da `Salda` la funzione comune che blocca le voci con `FOR UPDATE`, verifica e salda (D3, D4) e usarla per `POST /{id}/saldo`; verificare che `SaldoDareAvereTests` passi senza modifiche
- [x] 2.2 Aggiungere `POST /saldi` con `SaldoGruppoRichiesta`, validator e `SaldoGruppoDto`; test di integrazione: più debiti → una sola uscita, più crediti → una sola entrata, tutte le voci saldate con data e modalità
- [x] 2.3 Test dei rifiuti di `POST /saldi`, ognuno con verifica che nessuna voce cambi e nessun movimento nasca: voce già saldata e categoria non configurata → 409; tipi o controparti diversi, elenco vuoto, oltre 100 o con doppioni, somma oltre il massimo → 400 su `vociIds`; modalità disattivata o di altra abitazione → 400 su `modalitaPagamentoId`. Verificare anche che "Paolo" e "paolo" si raggruppino
- [x] 2.4 Test di isolamento: voce di un altro membro, voce di un'altra abitazione e utente non membro → 404 senza saldi
- [x] 2.5 Test di concorrenza: due `POST /saldi` contemporanei con una voce in comune danno un 200 e un 409 e un solo movimento
- [x] 2.6 Aggiungere `vociNelSaldo` e `importoSaldo` a `VoceDareAvereDto`; test sull'elenco per voce aperta (0, null), saldata da sola (1) e raggruppata

## 3. Backend – Annullamento, eliminazione e modifica

- [x] 3.1 Aggiungere `?ambito=gruppo|voce` a `DELETE /{id}/saldo` con il blocco di D3; test: gruppo (predefinito) riapre tutte le voci ed elimina il movimento, voce riduce importo e descrizione, ultima voce elimina il movimento, ambito non valido → 400, voce aperta → 409
- [x] 3.2 Adeguare `DELETE /{id}`: ricalcola il movimento se restano altre voci, altrimenti lo elimina; test su entrambi i casi
- [x] 3.3 Applicare il blocco della voce anche a `PUT /{id}`, così l'importo non cambia durante un saldo; verificare che `VociDareAvereTests` passi
- [x] 3.4 Test ripartizione: con ripartizione attiva il movimento raggruppato è Personale del proprietario; dopo l'annullamento di una voce la quota è pari al nuovo importo e i saldi tra membri restano a zero, anche se la ripartizione è stata disattivata nel frattempo

## 4. Frontend – Servizio e modale

- [x] 4.1 Aggiornare `core/modelli.ts` e `dare-avere.service.ts` (`saldaGruppo`, parametro `ambito` in `annullaSaldo`, nuovi campi della voce); estendere `dare-avere.service.spec.ts` sulle chiamate HTTP
- [x] 4.2 Far accettare a `saldo-modale.component` l'input `voci`: riepilogo e totale con più voci, rotta singola o `/saldi` secondo il numero; adeguare il chiamante e la spec del componente, con il caso a una voce invariato

## 5. Frontend – Pagina Dare/Avere

- [x] 5.1 Aggiungere lo stato di selezione in `dare-avere.page.ts` (Id scelti, totale, voci selezionabili, azzeramenti di D5) con spec: blocco di tipo e controparte diversi, totale, azzeramento a cambio filtro e abitazione, pulizia dopo la ricarica
- [x] 5.2 Aggiungere al template pulsante «Seleziona», checkbox, barra con numero, totale e nota, scorrimenti disattivati e «+» nascosto; spec: pulsante assente con meno di due voci aperte o con altri filtri, il tocco seleziona invece di aprire la modifica
- [x] 5.3 Collegare «Salda» della barra alla modale; spec: dopo il saldo la selezione si chiude, l'elenco si ricarica e gli avvisi di soglia appaiono, con la rinuncia la selezione resta
- [x] 5.4 Mostrare «Pagata con altre N voci · totale X» sulle voci raggruppate e aggiornare il suggerimento in fondo alla pagina; spec sulla presenza per i gruppi e sull'assenza per le voci singole
- [x] 5.5 Chiedere «Solo questa voce» o «Tutto il gruppo» nell'annullamento e adeguare il messaggio di eliminazione; spec: ogni scelta invia l'`ambito` giusto, «No» non chiama il servizio, la voce singola conserva la conferma attuale

## 6. Verifica d'insieme

- [x] 6.1 Eseguire `dotnet test`, `npm run test:unit`, `npm run lint` e `npm run build` nel frontend e `openspec validate group-saldi --strict`; verificare che passino tutti
- [x] 6.2 Prova manuale nell'app: saldare insieme tre debiti verso la stessa controparte, controllare l'unico movimento nella scheda Movimenti, riaprire una sola voce e verificare il nuovo importo, poi annullare tutto il gruppo
