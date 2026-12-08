# Spec Delta

## ADDED Requirements

### Requirement: Importo nascosto del movimento
Il sistema SHALL indicare per ogni movimento restituito se il suo importo va nascosto
nell'elenco (`importoNascosto`). Il valore è vero se la categoria del movimento ha "Nascondi
importo", e falso per i giroconti, che non hanno categoria. Il valore segue sempre l'impostazione
attuale della categoria, anche per i movimenti già registrati. L'importo SHALL essere comunque
restituito per intero.

#### Scenario: Movimento di categoria nascosta
- **WHEN** "Stipendio" ha "Nascondi importo" attivo e l'utente chiede i movimenti di gennaio 2027
- **THEN** l'entrata "Stipendio" di 2.100,00 € ha `importoNascosto` vero e `importo` 2100

#### Scenario: Movimento di categoria non nascosta
- **WHEN** l'utente chiede i movimenti di gennaio 2027 e "Spesa alimentare" non ha "Nascondi importo"
- **THEN** l'uscita di 45,30 € di "Spesa alimentare" ha `importoNascosto` falso

#### Scenario: Giroconto
- **WHEN** l'utente chiede un giroconto da "Conto corrente" a "Contanti"
- **THEN** il giroconto ha `importoNascosto` falso

#### Scenario: Cambio dell'impostazione della categoria
- **WHEN** l'utente attiva "Nascondi importo" su "Regali" e rilegge i movimenti di dicembre 2026
- **THEN** anche le uscite di "Regali" registrate prima del cambio hanno `importoNascosto` vero

#### Scenario: Movimento di un'altra abitazione
- **WHEN** un utente chiede con `GET /api/v1/abitazioni/{abitazioneId}/movimenti/{id}` un movimento
  nascosto di un'abitazione di cui non è membro
- **THEN** il sistema risponde 404 e non restituisce né l'importo né `importoNascosto`

### Requirement: Importi nascosti nell'elenco
Nell'elenco della scheda Movimenti l'app SHALL mostrare `••••` al posto dell'importo dei movimenti
con importo nascosto. Accanto c'è un pulsante a occhio che mostra o rinasconde l'importo solo di
quella riga. Gli importi mostrati SHALL tornare nascosti quando l'utente lascia la scheda. Il
dettaglio del movimento SHALL mostrare sempre l'importo, e i totali del mese restano invariati.

#### Scenario: Elenco con importo nascosto
- **WHEN** l'utente apre i movimenti di gennaio 2027 con l'entrata "Stipendio" nascosta
- **THEN** la riga di "Stipendio" mostra "+ ••••" e il pulsante "Mostra importo"
- **AND** le altre righe mostrano l'importo come prima

#### Scenario: Mostrare l'importo di una riga
- **WHEN** l'utente tocca il pulsante a occhio sulla riga di "Stipendio"
- **THEN** la riga mostra "+2.100,00 €" e il pulsante diventa "Nascondi importo"
- **AND** il dettaglio del movimento non si apre
- **AND** gli altri importi nascosti restano nascosti

#### Scenario: Rinascondere l'importo
- **WHEN** l'utente tocca di nuovo il pulsante a occhio sulla riga di "Stipendio"
- **THEN** la riga torna a mostrare "+ ••••"

#### Scenario: Ritorno alla scheda
- **WHEN** l'utente mostra l'importo di "Stipendio", passa alla scheda Bollette e torna su Movimenti
- **THEN** l'importo di "Stipendio" è di nuovo nascosto

#### Scenario: Dettaglio sempre in chiaro
- **WHEN** l'utente tocca la riga di "Stipendio" senza averne mostrato l'importo
- **THEN** il dettaglio si apre con l'importo 2.100,00 € leggibile e modificabile

#### Scenario: Totali invariati
- **WHEN** gennaio 2027 contiene l'entrata nascosta "Stipendio" di 2.100,00 €
- **THEN** il totale entrate e il saldo del mese la includono e restano sempre visibili

#### Scenario: Movimento in coda offline
- **WHEN** l'utente registra offline un'entrata di categoria "Stipendio", che ha "Nascondi importo"
- **THEN** la riga in coda mostra "+ ••••" con il pulsante a occhio, come i movimenti già salvati

#### Scenario: Categoria non nascosta
- **WHEN** nessuna categoria dell'abitazione ha "Nascondi importo"
- **THEN** l'elenco non mostra alcun pulsante a occhio
