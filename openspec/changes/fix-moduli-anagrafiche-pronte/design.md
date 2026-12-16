# Design

## Context

Le due pagine passano gli elenchi alle modali come valori presi al momento dell'apertura, e le modali scelgono i valori proposti in `ngOnInit`.

- `movimenti.page.ts` attende già `primaLetturaAnagrafiche`, ma il suo valore iniziale è una promessa risolta: la lettura vera parte in un `effect` solo quando `abitazioneId()` non è più `null`.
- `bollette.page.ts` non attende nulla.

## Goals / Non-Goals

**Goals:**
- Un solo meccanismo di attesa, usato dalle due pagine.

**Non-Goals:**
- Aggiornare una modale già aperta quando arrivano i dati.
- Cambiare `AbitazioneCorrenteService` o le modali.
- Le altre pagine che aprono moduli (non analizzate in questa change).

## Decisions

1. **Helper `PrimaLettura` in `shared/prima-lettura.ts`**: nasce con una promessa in sospeso; `avvia(lettura)` la collega alla prima lettura e, ai cambi di abitazione, la sostituisce con la nuova; `pronta()` restituisce quella corrente. Le pagine chiamano `avvia` nell'`effect` che già legge le anagrafiche.
   *Alternativa scartata:* disabilitare «+» finché i dati non ci sono. Richiede di toccare i template e fa lampeggiare il pulsante a ogni apertura.

2. **Attesa dentro `apri`, `apriInCoda` e `paga`**, dopo i controlli di connessione esistenti.

3. **Un indicatore «apertura in corso» per pagina** fa ignorare le richieste successive finché la modale non è presentata.

**Database ed endpoint:** nessuna tabella, colonna, vincolo o indice toccati; nessun endpoint nuovo o modificato.

## Risks / Trade-offs

- [Con l'API in avvio a freddo il pulsante sembra non rispondere per qualche secondo] → accettato: Movimenti si comporta già così quando la lettura è partita; un indicatore di attesa si potrà aggiungere se serve.
- [L'utente cambia scheda durante l'attesa e il modulo si apre sopra un'altra pagina] → accettato: finestra di pochi secondi, e il modulo si chiude con «Annulla».
- [Profilo mai scaricato e irraggiungibile: l'abitazione non arriva] → il modulo non si apre; senza abitazione non sarebbe comunque utilizzabile.
