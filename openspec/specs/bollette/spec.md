# bollette Specification

## Purpose

Registrare le bollette di ciascuna utenza con periodo di competenza, consumo, importo e scadenza, seguirne lo stato fino al pagamento e, al pagamento, generare automaticamente il movimento collegato, così che le spese per le utenze confluiscano nei movimenti dell'abitazione.

## Requirements

### Requirement: Registrazione bolletta
Ogni membro MUST poter registrare una bolletta per un'utenza attiva indicando:
numero documento opzionale, data di emissione, periodo di competenza (dal–al),
consumo opzionale, importo, data di scadenza, note opzionali.

#### Scenario: Bolletta luce
- **WHEN** l'utente registra per "Luce casa" il periodo 01/11/2026–31/12/2026,
  consumo 420 kWh, importo 118,60 €, scadenza 20/01/2027
- **THEN** il sistema la salva con un `Id` numerico generato e stato "Da pagare"
- **AND** calcola il costo unitario 0,2824 €/kWh

#### Scenario: Periodo non valido
- **WHEN** la data di fine periodo è anteriore alla data di inizio
- **THEN** il sistema risponde 400

#### Scenario: Bolletta senza consumo
- **WHEN** l'utente registra una bolletta Internet senza consumo
- **THEN** il sistema la accetta e non calcola il costo unitario

#### Scenario: Conguaglio a credito
- **WHEN** l'utente registra una bolletta con importo negativo (rimborso)
- **THEN** il sistema la accetta e la segnala come "a credito"

### Requirement: Periodi sovrapposti
Il sistema MUST avvisare, senza bloccare il salvataggio, quando il periodo di una nuova bolletta
si sovrappone a quello di un'altra bolletta della stessa utenza.

#### Scenario: Sovrapposizione
- **WHEN** esiste una bolletta 01/11–31/12 e l'utente ne registra una 15/12–15/02
- **THEN** il sistema salva la bolletta e la risposta contiene un avviso di sovrapposizione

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

### Requirement: Modifica bolletta pagata
Se l'utente modifica importo di una bolletta pagata, il sistema SHALL aggiornare
anche il movimento collegato.

#### Scenario: Correzione importo
- **WHEN** l'utente corregge l'importo di una bolletta pagata da 118,60 € a 116,80 €
- **THEN** anche il movimento collegato vale 116,80 €

### Requirement: Isolamento bollette tra abitazioni
Il sistema MUST rendere le bollette visibili e modificabili solo dai membri dell'abitazione.

#### Scenario: Pagamento di bolletta di un'altra abitazione
- **WHEN** un utente chiama il pagamento, nella rotta di "Casa Milano", sull'Id di una bolletta di "Casa al mare"
- **THEN** il sistema risponde 404 e non crea movimenti

#### Scenario: Pagamento con modalità di un'altra abitazione
- **WHEN** si paga una bolletta di "Casa Milano" indicando una modalità di "Casa al mare"
- **THEN** il sistema risponde 400
