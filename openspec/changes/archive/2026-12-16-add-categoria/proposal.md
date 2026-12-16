# Proposal

## Why

Oggi le utenze si distinguono solo per tipo (Luce, Gas, Acqua...), un insieme fisso: non si può
chiedere quanto costa l'energia della casa nel suo insieme, né quanto pesano i conguagli. Serve
una classificazione configurabile delle utenze (es. "Spesa energetica") e un segno esplicito sui
conguagli per analizzare queste spese nel tempo.

## What Changes

- Nuova anagrafica **Categorie utenze** (lookup) per abitazione: nome, attiva/disattivata, pagina
  in Impostazioni, creazione in linea «+ Nuovo…» dal modulo utenza. È distinta dalle categorie
  dei movimenti (Entrata/Uscita), che non cambiano.
- Ogni utenza può avere **una categoria utenza**, facoltativa.
- Ogni abitazione, nuova o esistente, riceve la categoria "Spesa energetica", assegnata alle utenze
  esistenti di tipo Luce e Gas; si può rinominare, disattivare o eliminare.
- Ogni bolletta ha il flag **Conguaglio**, a debito o a credito. Una bolletta con importo negativo è
  sempre un conguaglio, comprese quelle già registrate.
- Su una bolletta di conguaglio si può indicare la **quota di conguaglio**, la parte del totale
  dovuta al conguaglio; se non indicata vale l'intera bolletta.
- La **Dashboard** mostra le spese per categoria di utenza (totale, confronto con l'anno precedente,
  di cui conguagli) e permette di filtrare per categoria il costo utenze mensile e il costo unitario.

Fuori ambito: filtro per categoria nella scheda Bollette, ripartizione della quota sui periodi
passati a cui si riferisce, riconoscimento automatico del conguaglio dalla lettura della bolletta.

## Capabilities

### New Capabilities

- `categorie-utenza`: anagrafica configurabile delle categorie di utenza, dati iniziali,
  disattivazione, isolamento tra abitazioni e pagina nell'app.

### Modified Capabilities

- `utenze`: l'utenza ha una categoria utenza facoltativa.
- `bollette`: la bolletta si può segnare come conguaglio, con la quota dovuta al conguaglio.
- `dashboard`: analisi delle spese e dei conguagli per categoria di utenza e filtro per categoria.
- `lookup-anagrafiche`: «+ Nuovo…» anche per la categoria dell'utenza.

## Impact

- Database: nuova tabella `CategoriaUtenza`, colonne `Utenza.CategoriaUtenzaId` e
  `Bolletta.Conguaglio` e `Bolletta.QuotaConguaglio`, una migration con popolamento dei dati esistenti.
- API: nuovo `/api/v1/abitazioni/{abitazioneId}/categorie-utenza`; campi aggiunti a utenze,
  bollette, `dashboard/utenze` e `dashboard/costi-unitari`. Solo aggiunte, nessun breaking change.
- Frontend: Impostazioni, modale utenza, modale ed elenco bollette, Dashboard, direttiva
  `lookup-nuovo`, `core/modelli.ts`.
