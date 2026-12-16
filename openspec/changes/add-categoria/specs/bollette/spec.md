# Spec Delta

## ADDED Requirements

### Requirement: Bolletta di conguaglio
Ogni membro MUST poter segnare una bolletta come conguaglio, a debito o a credito, in creazione
e in modifica, anche se pagata. Il flag vale `false` se non indicato. Una bolletta con importo
negativo MUST risultare sempre conguaglio. Il flag MUST NOT cambiare importo, stato o movimento
di pagamento.

#### Scenario: Conguaglio a debito
- **WHEN** l'utente registra per "Gas" una bolletta di 240 € segnata come conguaglio
- **THEN** il sistema la salva con `conguaglio = true` e l'elenco delle bollette mostra "Conguaglio"

#### Scenario: Conguaglio a credito
- **WHEN** l'utente registra una bolletta di -20 € senza indicare il flag
- **THEN** il sistema la salva con `conguaglio = true`

#### Scenario: Bollette esistenti
- **WHEN** viene introdotta la funzione
- **THEN** le bollette con importo negativo sono conguagli e le altre no

#### Scenario: Bolletta di un'altra abitazione
- **WHEN** un utente modifica, nella rotta di "Casa Milano", il flag di una bolletta di "Casa al mare"
- **THEN** il sistema risponde 404 e non salva nulla

### Requirement: Quota di conguaglio
Su una bolletta di conguaglio ogni membro MUST poter indicare la quota dovuta al conguaglio, già
compresa nell'importo. La quota è facoltativa (se assente vale l'intera bolletta), può essere
positiva o negativa anche oltre l'importo, e MUST NOT essere zero. Senza conguaglio il sistema
SHALL non conservarla.

#### Scenario: Quota dentro una bolletta ordinaria
- **WHEN** l'utente registra una bolletta di 300 € di conguaglio con quota 120 €
- **THEN** il sistema salva `quotaConguaglio = 120`, l'importo resta 300 € e l'elenco mostra
  "Conguaglio" con 120 €

#### Scenario: Quota a credito
- **WHEN** l'utente registra una bolletta di conguaglio di 80 € con quota -30 €
- **THEN** il sistema la salva

#### Scenario: Quota non indicata
- **WHEN** l'utente segna come conguaglio una bolletta di 240 € senza quota
- **THEN** `quotaConguaglio` è nullo e l'analisi conta 240 € di conguaglio

#### Scenario: Quota zero
- **WHEN** l'utente indica quota 0
- **THEN** il sistema risponde 400 indicando il campo `quotaConguaglio`

#### Scenario: Conguaglio tolto
- **WHEN** l'utente toglie il conguaglio da una bolletta positiva con una quota
- **THEN** il sistema la salva con `quotaConguaglio` nullo
