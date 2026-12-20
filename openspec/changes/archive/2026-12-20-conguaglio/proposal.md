# Proposal

## Why

Oggi il pagamento di una bolletta di conguaglio registra nei movimenti l'intero importo. La quota
di conguaglio deve invece essere sottratta: con una bolletta di 300 € e quota 120 €, il movimento
deve essere di 180 €.

## What Changes

- Il movimento di pagamento di una bolletta positiva con quota di conguaglio positiva vale
  importo − quota.
- Senza quota indicata, con quota negativa o con bolletta a credito (importo negativo) il
  movimento resta pari all'importo assoluto, come oggi.
- **BREAKING**: su una bolletta positiva la quota positiva deve essere minore dell'importo
  (oggi è ammessa anche oltre l'importo).
- **BREAKING**: i movimenti delle bollette già pagate vengono ricalcolati, con le relative quote
  di ripartizione. Cambiano di conseguenza totali mensili, saldi dei conti, saldi tra membri e
  entrate/uscite della dashboard anche nel passato.
- Il modulo di pagamento mostra l'importo che verrà registrato; il testo d'aiuto della quota
  spiega che viene sottratta.
- Invariati: importo della bolletta, costo utenze e statistiche di conguaglio della dashboard,
  costo unitario.

## Capabilities

### New Capabilities

Nessuna.

### Modified Capabilities

- `bollette`: importo del movimento di pagamento, limite della quota di conguaglio, effetto del
  conguaglio sul movimento collegato e ricalcolo dei movimenti già registrati.

## Impact

- Backend: dominio `Bolletta`, validazione in `BolletteEndpoints`, migrazione EF Core di soli dati.
- Frontend: `bolletta-modale` e `pagamento-modale`.
- API: stessi endpoint e stessi DTO; nuovo errore 400 su `quotaConguaglio`.
