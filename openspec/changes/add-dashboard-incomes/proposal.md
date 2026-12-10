# Proposal

## Why

La dashboard mostra solo le uscite: non si vede quanto entra in casa nel corso dell'anno. Le
entrate però sono spesso personali (lo stipendio di Mario sul suo conto) e oggi qualsiasi membro
le vede tutte nella scheda Movimenti. Per mostrare le entrate serve prima una regola di
riservatezza: ogni membro vede solo le entrate sue o condivise, mai quelle personali degli altri.

## What Changes

- Nuova regola di **proprietà delle entrate**, ricavata dagli intestatari del conto collegato alla
  modalità dell'entrata (o, se la modalità non ha conto, dal titolare della modalità):
  - *mia*: conto intestato solo a me (o modalità senza conto di cui sono titolare);
  - *condivisa*: conto comune (senza intestatari), conto cointestato di cui sono intestatario,
    modalità senza conto e senza titolare, entrata che è il rimborso di una bolletta;
  - *di altri*: tutte le altre. La proprietà si calcola a ogni richiesta, mai memorizzata.
- La dashboard aggiunge le **entrate dell'anno**: totale con confronto sull'anno precedente ed
  entrate mensili per categoria, calcolate solo sulle entrate mie e condivise.
- **BREAKING** (comportamento): nella scheda Movimenti le entrate di altri spariscono da elenco,
  dettaglio e totali del mese; leggerle, modificarle o eliminarle per Id risponde 404.
- Non si può registrare (a mano, da import o in modifica) un'entrata con una modalità di altri:
  il sistema risponde 400 sul campo `modalitaPagamentoId`; il modulo del movimento propone per le
  entrate solo le modalità utilizzabili.
- Le uscite e i giroconti restano visibili a tutti i membri, come oggi.

## Capabilities

### New Capabilities
- `visibilita-entrate`: regola di proprietà delle entrate (mie, condivise, di altri) e vincoli
  di lettura e scrittura che ne derivano per ogni membro.

### Modified Capabilities
- `dashboard`: aggiunge le entrate dell'anno (totale, confronto, mensile per categoria) e le
  mostra nella scheda Dashboard; lo stato "nessun dato" considera anche le entrate.
- `movimenti`: elenco, totali, modifica ed eliminazione escludono le entrate di altri; il modulo
  propone per le entrate solo modalità proprie o condivise.

## Impact

- Backend: `DashboardEndpoints` (nuovo `GET /dashboard/entrate`), `MovimentiEndpoints`
  (filtro di visibilità e verifica sulla modalità), import da Excel/CSV (verifica per riga),
  `ModalitaPagamentoDto` (flag `utilizzabilePerEntrate` per l'utente corrente). Nessuna migration:
  la regola usa colonne esistenti (`ContoId`, `TitolareUtenteId`, `IntestatarioConto`).
- Frontend: `DashboardService` e pagina Dashboard (sezione Entrate), modulo movimento (modalità
  proposte per le entrate), modelli TypeScript.
- Fuori ambito: saldi dei conti in Impostazioni → Conti e ricorrenze di tipo Entrata restano
  visibili a tutti i membri (vedi design.md).
