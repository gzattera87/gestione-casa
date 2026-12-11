## MODIFIED Requirements

### Requirement: Disattivazione invece di cancellazione
Il sistema MUST disattivare, e non cancellare, una categoria usata da movimenti o indicata come
categoria debiti o crediti nelle impostazioni dare/avere dell'abitazione.
Una categoria mai usata MAY essere cancellata fisicamente.

#### Scenario: Eliminazione di categoria usata
- **WHEN** l'utente elimina una categoria con movimenti associati
- **THEN** il sistema imposta `Attiva = false`
- **AND** la categoria non è più proposta nei nuovi movimenti
- **AND** i movimenti esistenti continuano a mostrarla

#### Scenario: Eliminazione di categoria mai usata
- **WHEN** l'utente elimina una categoria senza movimenti
- **THEN** il sistema la cancella

#### Scenario: Eliminazione di categoria delle impostazioni dare/avere
- **WHEN** l'utente elimina "Prestiti", senza movimenti ma indicata come categoria debiti nelle impostazioni dare/avere
- **THEN** il sistema imposta `Attiva = false` invece di cancellarla
- **AND** le impostazioni dare/avere continuano a indicarla, segnalata come disattivata
