# Proposal

## Why

La barra in basso ha sei schede (Movimenti, Bollette, Spesa, Dare/Avere, Dashboard,
Impostazioni): su un telefono da 360 px le etichette sono rimpicciolite a 11 px e i
pulsanti sono stretti e difficili da toccare. Le sezioni usate ogni giorno sono
Movimenti, Spesa e Dare/Avere; Bollette, Dashboard e Impostazioni si aprono più di rado
e possono stare un tocco più in là.

## What Changes

- La barra in basso mostra quattro voci: **Movimenti**, **Spesa**, **Dare/Avere** e
  **La mia area**.
- **La mia area** non apre una pagina: al tocco "esplode" un menu a ventaglio (stile
  speed-dial FAB) con tre scelte etichettate, **Bollette**, **Dashboard** e
  **Impostazioni**, sopra uno sfondo scurito che copre la pagina.
- Il menu si chiude scegliendo una voce, toccando di nuovo "La mia area", toccando lo
  sfondo o con il tasto Indietro di Android.
- "La mia area" appare selezionata quando la pagina aperta è Bollette, Dashboard,
  Impostazioni o una loro sottopagina.
- Le rotte restano invariate (`/tabs/bollette`, `/tabs/dashboard`, `/tabs/impostazioni/...`):
  link profondi, notifiche dei promemoria e navigazioni interne continuano a funzionare.
- **BREAKING (solo interfaccia)**: Bollette, Dashboard e Impostazioni non sono più
  raggiungibili con un solo tocco dalla barra.

## Capabilities

### New Capabilities
- `navigazione`: struttura della navigazione principale dell'app: voci della barra in
  basso, menu "La mia area" con le sezioni secondarie, evidenziazione della voce attiva.

### Modified Capabilities
<!-- Nessuna: le sezioni Bollette, Dashboard e Impostazioni mantengono requisiti e rotte;
     cambia solo il modo di raggiungerle, descritto dalla nuova capability. -->

## Impact

- Frontend: `frontend/src/app/tabs/` (`tabs.page.html`, `.ts`, `.scss`, `.spec.ts`);
  nuovo componente del menu "La mia area".
- Nessun impatto su backend, API, database, rotte o versione dell'app.
- I FAB "+" delle singole pagine (in basso a destra) restano: il menu aperto li copre con
  il proprio sfondo.
