## Why

L'obiettivo principale è capire quanto costa la casa in utenze. Le bollette hanno
informazioni che un semplice movimento non ha: periodo di competenza, consumo,
unità di misura, scadenza, stato di pagamento. Servono per calcolare costo
mensile reale e costo unitario (€/kWh, €/Smc, €/m³).

## What Changes

- Nuova entità `Utenza` (luce, gas, acqua, internet, TARI, condominio...) con fornitore
  e codice di fornitura (POD/PDR).
- Nuova entità `Bolletta` con periodo, consumo, importo, scadenza.
- Pagamento di una bolletta: crea automaticamente il movimento di uscita collegato
  nella categoria di sistema "Utenze".
- Elenco bollette con evidenza di quelle in scadenza e scadute.

## Capabilities

### New Capabilities

- `utenze`: anagrafica delle forniture della casa.
- `bollette`: registrazione, pagamento e consultazione delle bollette.

### Modified Capabilities

Nessuna.

## Impact

- Tabelle `Utenza`, `Bolletta`; migration `AddUtenzeBollette`.
- Endpoint `/api/v1/utenze`, `/api/v1/bollette`.
- Frontend: scheda Bollette, Impostazioni → Utenze.
