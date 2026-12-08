# Spec Delta

## ADDED Requirements

### Requirement: Bollette generate da una ricorrenza
Il sistema SHALL indicare per ogni bolletta se è stata generata da una ricorrenza, con il nome
della ricorrenza. Una bolletta generata MUST restare modificabile, pagabile, con pagamento
annullabile ed eliminabile come le altre, senza effetti sulla ricorrenza.

#### Scenario: Indicazione nell'elenco
- **WHEN** l'utente apre la scheda Bollette e c'è la bolletta di "Fibra casa" generata da "Internet"
- **THEN** la bolletta mostra l'icona della ripetizione e, nel dettaglio, "Da ricorrenza: Internet"

#### Scenario: Importo reale diverso
- **WHEN** l'utente corregge l'importo della bolletta generata da 29,90 € a 31,40 € e aggiunge
  il numero documento
- **THEN** la bolletta vale 31,40 € e la ricorrenza "Internet" resta a 29,90 €
- **AND** se la bolletta è pagata, anche il movimento collegato vale 31,40 €

#### Scenario: Annullamento di un pagamento automatico
- **WHEN** l'utente annulla il pagamento di una bolletta registrata già pagata da una ricorrenza
- **THEN** il movimento collegato viene eliminato, la bolletta torna "Da pagare" e la ricorrenza
  non la registra di nuovo

#### Scenario: Bolletta generata di un'altra abitazione
- **WHEN** un utente chiama `GET /api/v1/abitazioni/{abitazioneId}/bollette/{id}` con l'Id di
  una bolletta generata in un'altra abitazione
- **THEN** il sistema risponde 404

## MODIFIED Requirements

### Requirement: Pagamento bolletta
Ogni membro MUST poter segnare una bolletta come pagata indicando data e modalità
di pagamento. Il sistema SHALL creare nella stessa transazione un movimento
collegato: Uscita nella categoria di sistema "Utenze", oppure Entrata nella
categoria di sistema "Rimborsi utenze" se l'importo è negativo, con importo
assoluto, il fornitore dell'utenza (se presente) e descrizione
"Bolletta <utenza> <periodo>".

#### Scenario: Pagamento
- **WHEN** l'utente segna come pagata la bolletta da 118,60 € il 18/01/2027 con "Conto corrente"
- **THEN** la bolletta passa a "Pagata" con data pagamento 18/01/2027
- **AND** esiste un movimento di uscita di 118,60 € in data 18/01/2027 su "Conto corrente"
  collegato alla bolletta

#### Scenario: Fornitore dell'utenza
- **WHEN** l'utente paga una bolletta di "Luce casa", che ha fornitore "EnergiaX"
- **THEN** il movimento collegato riporta il fornitore "EnergiaX"
- **AND** se l'utenza non ha fornitore il movimento non ne riporta alcuno

#### Scenario: Modalità proposta
- **WHEN** l'utente apre il pagamento di una bolletta la cui utenza ha una modalità abituale
- **THEN** il modulo propone quella modalità e la data di oggi

#### Scenario: Modalità proposta dalla categoria
- **WHEN** l'utente apre il pagamento di una bolletta la cui utenza non ha una modalità abituale
  e la categoria della bolletta ("Utenze", o "Rimborsi utenze" se a credito) ha come modalità
  abituale "Conto BancaX", attiva
- **THEN** il modulo propone "Conto BancaX"
- **AND** se nemmeno la categoria ha una modalità abituale attiva, propone la predefinita
  dell'abitazione

#### Scenario: Annullamento pagamento
- **WHEN** l'utente annulla il pagamento di una bolletta pagata
- **THEN** il movimento collegato viene eliminato e la bolletta torna "Da pagare"

#### Scenario: Movimento collegato
- **WHEN** l'utente prova a eliminare dalla scheda Movimenti un movimento collegato a una bolletta
- **THEN** il sistema risponde 409 indicando di annullare il pagamento dalla bolletta
