# Proposal

## Why

Oggi ogni voce dare/avere si salda da sola e genera un proprio movimento. Se Mario restituisce a Paolo tre prestiti con un solo bonifico, deve ripetere il saldo tre volte e si ritrova tre uscite che non corrispondono all'unica riga dell'estratto conto.

## What Changes

- Nell'elenco delle voci aperte si possono **selezionare più voci** e segnarle come saldate in un'unica operazione, con una sola data e una sola modalità di pagamento.
- Il saldo raggruppato genera **un solo movimento**, pari alla somma delle voci.
- Si raggruppano solo voci dello **stesso tipo** (tutti debiti o tutti crediti) e della **stessa controparte**. Niente compensazione tra debiti e crediti.
- Le voci saldate insieme ad altre lo **indicano nell'elenco**, con il numero di voci e il totale pagato.
- Annullando il saldo di una voce raggruppata, **l'app chiede ogni volta** se annullare tutto il gruppo o solo quella voce. Nel secondo caso il movimento resta, con importo e descrizione ricalcolati sulle voci rimaste.
- Eliminare una voce di un gruppo riduce il movimento. Il movimento sparisce solo con l'ultima voce.
- Il saldo di una voce singola resta com'è.

## Capabilities

### New Capabilities

Nessuna.

### Modified Capabilities

- `dare-avere`: nuovi requisiti per selezione multipla, saldo raggruppato e indicazione del gruppo; modificati eliminazione di una voce saldata, ripartizione del debito saldato e annullamento del saldo, che oggi presuppongono un movimento per ogni voce.

## Impact

- **Database**: un movimento può saldare più voci, quindi gli indici UNIQUE su `VoceDareAvere.MovimentoId` diventano non univoci (migration EF Core, nessuna modifica ai dati).
- **API**: nuovo `POST /dare-avere/saldi`; parametro opzionale `ambito` su `DELETE /dare-avere/{id}/saldo`; due campi in più in `VoceDareAvereDto`. Tutto additivo: i client esistenti continuano a funzionare.
- **Backend**: `DareAvereEndpoints`, `VoceDareAvere`, `Movimento`, `VoceDareAvereConfigurazione` e i controlli sul movimento collegato in `MovimentiEndpoints`.
- **Frontend**: `dare-avere.page`, `saldo-modale.component`, `dare-avere.service`, `core/modelli.ts`.
