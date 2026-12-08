# Spec Delta

## MODIFIED Requirements

### Requirement: Pagamento bolletta
Ogni membro MUST poter segnare una bolletta come pagata indicando data e modalità
di pagamento. Il sistema SHALL creare nella stessa transazione un movimento
collegato: Uscita nella categoria di sistema "Utenze", oppure Entrata nella
categoria di sistema "Rimborsi utenze" se l'importo è negativo, con importo
assoluto e descrizione
"Bolletta <utenza> <periodo>".

#### Scenario: Pagamento
- **WHEN** l'utente segna come pagata la bolletta da 118,60 € il 18/01/2027 con "Conto corrente"
- **THEN** la bolletta passa a "Pagata" con data pagamento 18/01/2027
- **AND** esiste un movimento di uscita di 118,60 € in data 18/01/2027 su "Conto corrente"
  collegato alla bolletta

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

### Requirement: Stato e scadenze
Il sistema SHALL esporre per ogni bolletta lo stato: Pagata, Da pagare,
In scadenza (scadenza entro 7 giorni), Scaduta (scadenza passata e non pagata).
L'app SHALL aprire la scheda Bollette con il filtro anno impostato sull'anno corrente.

#### Scenario: Elenco bollette
- **WHEN** l'utente apre la scheda Bollette
- **THEN** vede in cima le bollette scadute e in scadenza, poi le altre per scadenza decrescente
- **AND** può filtrare per utenza e per anno

#### Scenario: Anno corrente preselezionato
- **WHEN** l'utente apre la scheda Bollette l'08/12/2026
- **THEN** il filtro anno vale 2026 e l'elenco contiene solo le bollette il cui periodo di
  competenza tocca il 2026
- **AND** l'utente può scegliere un altro anno oppure "Tutti gli anni"

#### Scenario: Filtro mantenuto nella sessione
- **WHEN** l'utente sceglie "Tutti gli anni", passa alla scheda Movimenti e torna su Bollette
- **THEN** il filtro resta "Tutti gli anni" finché l'app non viene riaperta
