# Proposal

## Why

L'obiettivo dell'app è capire quanto costa la casa nel tempo, ma oggi i dati si
vedono solo come elenco mensile di movimenti e come elenco di bollette: la scheda
Dashboard esiste già nella tab bar ma mostra solo un segnaposto. Con movimenti,
categorie, bollette e `RipartizioneMensile` già in produzione, ci sono tutti i dati
per dare le prime risposte aggregate senza toccare il modello.

## What Changes

- Nuovi endpoint di sola lettura sotto `/api/v1/abitazioni/{abitazioneId}/dashboard/...`,
  calcolati al volo dai dati esistenti (nessuna tabella nuova, nessuna migrazione):
  - **Spesa mensile per categoria** di un anno: uscite per mese e per categoria
    (criterio di cassa: data del movimento), con il totale mensile dello stesso
    mese dell'anno precedente per il confronto.
  - **Spesa per membro** dell'anno: totale uscite per membro che ha registrato il
    movimento (`CreatoDaUtenteId`), compresi gli ex membri.
  - **Costo utenze ripartito per mese** (criterio di competenza): ogni bolletta,
    pagata o no, ripartita con `RipartizioneMensile` sui mesi del periodo, per
    utenza, con il confronto con l'anno precedente.
  - **Costo unitario nel tempo** (€/kWh, €/Smc, €/m³): un punto per bolletta con
    consumo, raggruppato per utenza, su un intervallo di mesi.
- La pagina Dashboard del frontend sostituisce il segnaposto con: selettore
  dell'anno, riepilogo (totale anno e variazione sull'anno precedente), grafico
  della spesa mensile per categoria, grafico del costo utenze per mese con l'anno
  precedente, grafico del costo unitario per utenza, elenco della spesa per membro.
- Grafici con Chart.js, dietro due componenti nostri (barre e linee) che ne
  nascondono l'API al resto dell'app; la libreria si carica solo aprendo la Dashboard.

## Capabilities

### New Capabilities
- `dashboard`: statistiche aggregate di un'abitazione (spesa per categoria e per
  membro, costo utenze per competenza, costo unitario nel tempo, confronto con
  l'anno precedente) e la loro presentazione nella scheda Dashboard.

### Modified Capabilities
<!-- Nessuna: la change legge movimenti e bollette senza cambiarne i requisiti. -->

## Impact

- **Backend**: nuovo modulo `Casa.Api/Dashboard/` (`IModuloAbitazione`) con i DTO e
  le query aggregate; riuso di `RipartizioneMensile` e `Bolletta.CalcolaCostoUnitario`
  di `Casa.Domain`. Nessuna modifica a entità, configurazioni EF o migrazioni.
- **Test**: nuovi test xUnit + Testcontainers in `backend/tests/Casa.Tests/Dashboard/`,
  incluso l'isolamento tra abitazioni.
- **Frontend**: `dashboard/` (pagina, servizio), componenti grafico in
  `shared/grafici/`, nuovi modelli in `core/modelli.ts`, test Vitest.
- **API**: solo aggiunte, nessuna rottura di compatibilità.
- **Dipendenze**: `chart.js` (v4) nel frontend, senza wrapper Angular; peso solo nel
  chunk lazy della Dashboard. Nessuna dipendenza nuova nel backend.
