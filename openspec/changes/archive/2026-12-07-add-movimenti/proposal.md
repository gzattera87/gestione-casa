## Why

È il cuore dell'app: registrare ogni entrata e uscita con categoria e modalità
di pagamento, e spostare denaro tra modalità (prelievo contanti, ricarica Satispay,
saldo carta di credito) senza falsare entrate e uscite.

## What Changes

- Nuova entità `Movimento` con tipo Entrata, Uscita o Giroconto.
- Elenco movimenti per mese con filtri (tipo, categoria, modalità, testo) e totali.
- Inserimento rapido (importo, categoria, data di oggi, modalità predefinita).
- Saldo corrente per ogni modalità di pagamento.
- Attivazione della regola "disattiva invece di cancellare" per categorie e modalità usate.

## Capabilities

### New Capabilities

- `movimenti`: registrazione, consultazione e giroconti.

### Modified Capabilities

- `modalita-pagamento`: aggiunta del saldo corrente calcolato.

## Impact

- Tabella `Movimento`; migration `AddMovimenti`.
- Endpoint `/api/v1/movimenti`, `/api/v1/modalita-pagamento/saldi`.
- Frontend: scheda Movimenti, pulsante "+" di inserimento rapido.
