# Casa — guida al lavoro con OpenSpec

## Cosa contiene questa cartella

```
openspec/
  config.yaml                     contesto di progetto e regole per l'AI
  specs/                          requisiti in vigore, uno per capability
  changes/
    add-sblocco-biometrico/       in corso
    archive/                      change completate, con data:
      setup-fondamenta/           1. soluzione, auth, Utente, Abitazione, MembroAbitazione
      add-anagrafiche/            2. Categoria, ModalitaPagamento (per abitazione)
      add-movimenti/              3. entrate, uscite, giroconti, saldi
      add-utenze-bollette/        4. Utenza, Bolletta, pagamento → movimento
      add-condivisione-abitazione/ 5. nuove abitazioni, inviti, membri, ruoli
      add-dashboard/              6. spesa per categoria e membro, utenze per mese, €/kWh e €/Smc
```
Ogni change ha `proposal.md` (perché), `specs/` (cosa: requisiti + scenari),
`design.md` (come: tabelle, endpoint) e `tasks.md` (checklist).

## Modello dati (tutte le PK sono `int` identity)

```
Utente *──* Abitazione            tramite MembroAbitazione (Ruolo: Amministratore | Membro)
                │
Abitazione 1──* Categoria
           1──* ModalitaPagamento   (TitolareUtenteId opzionale, ContoAddebitoId → se stessa)
           1──* Movimento           → Categoria, ModalitaPagamento (+ destinazione se giroconto),
                                      CreatoDaUtenteId
           1──* Utenza              → ModalitaPagamento abituale
           1──* Bolletta            → Utenza, Movimento (quando pagata), CreatoDaUtenteId
           1──* InvitoAbitazione    (Codice segreto, non chiave)
```

Regole chiave:
- I dati appartengono all'**abitazione**, non all'utente: tutti i membri li vedono e li modificano.
- Rotte di dominio: `/api/v1/abitazioni/{abitazioneId}/...`; un utente non membro riceve 404.
- FK composite `(AbitazioneId, XId)` su Movimento, Bolletta, Utenza: un riferimento
  verso un'altra abitazione è impossibile anche a livello di database.
- Eliminare un'abitazione elimina a cascata tutti i suoi dati.

## Come procedere

1. Installa la CLI (`npm install -g @fission-ai/openspec@latest`), crea il repo
   e lancia `openspec init`, scegliendo il tuo assistente AI.
2. Copia `config.yaml` e `changes/` dentro la cartella `openspec/` generata.
3. `openspec list` e `openspec validate --all` per controllare la struttura.
4. Rivedi la prima change: `openspec show setup-fondamenta`. Correggi a mano o
   ragionaci con l'assistente via `/opsx:explore`.
5. Implementa con `/opsx:apply setup-fondamenta`: l'assistente spunta i task.
6. Quando i test sono verdi, `/opsx:archive setup-fondamenta`: i requisiti
   confluiscono in `openspec/specs/` e la change va in archivio.
7. Ripeti per le change successive nell'ordine 1→5. La 5 (condivisione) può
   essere anticipata subito dopo la 2, se vuoi coinvolgere presto altri membri.

Regola d'oro: se durante lo sviluppo cambi idea su un comportamento, aggiorna
prima la spec della change, poi il codice.

## Prossime change (da creare con `/opsx:propose`)

- `add-movimenti-ricorrenti`: affitto, abbonamenti, rate.
- `add-promemoria-scadenze`: notifica push (FCM) ai membri per bollette in scadenza.
- `add-allegati-bollette`: PDF/foto della bolletta (Firebase Storage).
- `add-import-csv`: import dell'estratto conto della banca.
- `add-ripartizione-spese`: chi deve quanto a chi tra i membri (stile Splitwise).
- `add-offline`: inserimento offline con sincronizzazione.
