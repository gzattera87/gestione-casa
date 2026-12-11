# Tasks

Nessun task Backend: la change non tocca API, DB o migration.

## 1. Frontend: servizio di sblocco

- [x] 1.1 Aggiungere `timeoutMinuti?` a `ConfigSblocco`, con predefinito 5 se
  assente. Aggiungere il signal `timeoutMinuti` e il metodo
  `impostaTimeout(minuti)`, che salva in `Preferences`. Rimuovere
  `SOGLIA_BACKGROUND_MS`. Verifica: unit test in
  `sblocco-biometrico.service.spec.ts`:
  - config senza campo → 5;
  - `impostaTimeout(15)` persiste e sopravvive a una nuova istanza.
- [x] 1.2 Persistere l'istante di uscita in `localStorage`
  (`sbloccoNascostoIl`) all'evento `hidden`, senza sovrascriverlo. Rimuoverlo
  al ritorno, in `rilascia()` e in `cancellaConfigSblocco()`. Verifica: unit
  test sulla scrittura e sulla rimozione della chiave.
- [x] 1.3 Usare il tempo di blocco configurato in `cambioVisibilita()`. Verifica:
  aggiornare i test "59/61 secondi" in "4/6 minuti" con il predefinito, e
  aggiungere test per "Subito" (qualsiasi assenza blocca) e per 15 minuti.
- [x] 1.4 In `inizializza()`, con sblocco attivo, partire sbloccati solo se
  `sbloccoNascostoIl` è entro il tempo di blocco, poi rimuovere la chiave.
  Verifica: unit test per entro soglia (sbloccata e `attendiSblocco()` subito
  true), oltre soglia (bloccata), chiave assente (bloccata) e orologio indietro
  (bloccata).
- [x] 1.5 Aggiungere il flag `verificaInCorso` intorno a `verificaCredenziale` e
  `creaCredenziale`: in quel periodo `cambioVisibilita()` ignora gli eventi.
  Verifica: unit test con timeout "Subito", dove `hidden`/`visible` durante
  `sblocca()` riuscita lasciano l'app sbloccata.

## 2. Frontend: Impostazioni

- [x] 2.1 Aggiungere in `impostazioni.page.html` un `ion-select` "Blocca dopo",
  visibile solo con `sbloccoAttivo()`, con le opzioni Subito/1/5/15/30 minuti
  collegate a `timeoutMinuti` e `impostaTimeout`. Aggiornare il sottotitolo del
  toggle. Verifica: test in `impostazioni.page.spec.ts`:
  - select assente a sblocco spento;
  - presente con valore 5 a sblocco attivo;
  - il cambio chiama `impostaTimeout`.

## 3. Documentazione e verifica

- [x] 3.1 Aggiornare `docs/sblocco-biometrico.md`:
  - tempo di blocco configurabile, predefinito 5 minuti;
  - ricarica entro il tempo di blocco;
  - limite "chiusura e riapertura entro il tempo".

  Verifica: rileggere il documento e controllare che non citi più i 60 secondi.
- [x] 3.2 Eseguire `npm run test:unit` e
  `npx playwright test e2e/sblocco-biometrico.spec.ts` in `frontend/`.
  Verifica: tutti verdi.
- [x] 3.3 Prova manuale sullo smartphone (PWA installata), con sblocco attivo e
  5 minuti. Verifica:
  - passare a un'altra app per ~30 s e tornare: nessuna impronta;
  - restare via più di 5 minuti: impronta richiesta.

## Workflow follow-up

- Archiviare la change dopo il merge.
