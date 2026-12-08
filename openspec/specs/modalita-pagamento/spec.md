# modalita-pagamento Specification

## Purpose
Descrivere i mezzi con cui l'abitazione incassa e paga (conti, carte, contanti, portafogli digitali), con titolare, saldo iniziale e modalità predefinita, e calcolarne il saldo corrente a partire dai movimenti registrati.

## Requirements

### Requirement: Gestione modalità di pagamento
Ogni membro MUST poter creare, modificare e consultare le modalità di pagamento
dell'abitazione. Ogni modalità ha nome, tipo (Conto, Carta, Contanti,
PortafoglioDigitale, Altro), titolare opzionale (un membro dell'abitazione),
saldo iniziale e data del saldo iniziale opzionali, icona opzionale, ordine.

#### Scenario: Creazione modalità
- **WHEN** l'utente crea "Satispay" di tipo PortafoglioDigitale
- **THEN** il sistema la salva con un `Id` numerico generato e `Attiva = true`

#### Scenario: Nome duplicato
- **WHEN** si crea una modalità con lo stesso nome di una modalità esistente dell'abitazione
- **THEN** il sistema risponde 409

#### Scenario: Titolare
- **WHEN** Anna crea "Satispay Anna" indicando sé stessa come titolare
- **THEN** la modalità è visibile a tutti i membri e mostra Anna come titolare

#### Scenario: Titolare non membro
- **WHEN** si indica come titolare un utente che non è membro dell'abitazione
- **THEN** il sistema risponde 400

#### Scenario: Saldo iniziale
- **WHEN** l'utente crea "Conto BancaX" con saldo iniziale 1.250,00 € al 01/01/2027
- **THEN** il sistema salva importo e data del saldo iniziale

### Requirement: Carta collegata a un conto
Il sistema SHALL consentire, in modo facoltativo, di collegare una modalità di
tipo Carta alla modalità di tipo Conto su cui viene addebitata.

#### Scenario: Collegamento carta-conto
- **WHEN** l'utente crea "Carta di credito" collegata a "Conto BancaX"
- **THEN** il sistema salva il collegamento

#### Scenario: Collegamento non valido
- **WHEN** l'utente collega una carta a una modalità che non è di tipo Conto
- **THEN** il sistema risponde 400

### Requirement: Modalità predefinita
L'abitazione SHALL avere al massimo una modalità predefinita, proposta in automatico
nei nuovi movimenti.

#### Scenario: Cambio predefinita
- **WHEN** l'utente imposta "Satispay" come predefinita mentre "Conto BancaX" lo era
- **THEN** "Satispay" diventa predefinita e "Conto BancaX" non lo è più

### Requirement: Disattivazione invece di cancellazione
Il sistema MUST disattivare, e non cancellare, una modalità usata da movimenti, oppure
indicata come modalità abituale da un'utenza o da una categoria.

#### Scenario: Eliminazione di modalità usata
- **WHEN** l'utente elimina una modalità con movimenti associati
- **THEN** il sistema imposta `Attiva = false` e, se era predefinita, toglie il flag

#### Scenario: Eliminazione di modalità mai usata
- **WHEN** l'utente elimina una modalità senza movimenti
- **THEN** il sistema la cancella

#### Scenario: Modalità abituale di una categoria
- **WHEN** l'utente elimina "Bancomat", senza movimenti ma modalità abituale di "Spesa alimentare"
- **THEN** il sistema imposta `Attiva = false` e la categoria mantiene l'associazione
- **AND** il nuovo movimento in "Spesa alimentare" propone la modalità predefinita

### Requirement: Modalità iniziali
Alla creazione di un'abitazione il sistema SHALL creare le modalità "Conto corrente" (Conto,
predefinita) e "Contanti" (Contanti).

#### Scenario: Nuova abitazione
- **WHEN** viene creata un'abitazione
- **THEN** esistono le modalità "Conto corrente" e "Contanti"
- **AND** "Conto corrente" è la predefinita

### Requirement: Isolamento modalità tra abitazioni
Il sistema MUST rendere le modalità visibili e modificabili solo dai membri dell'abitazione a cui appartengono.

#### Scenario: Modalità di un'altra abitazione
- **WHEN** un membro di "Casa Milano" modifica, nella rotta di "Casa Milano", una modalità di "Casa al mare"
- **THEN** il sistema risponde 404

### Requirement: Saldo corrente per modalità
Il sistema SHALL calcolare per ogni modalità attiva il saldo corrente come:
saldo iniziale + entrate − uscite + giroconti in ingresso − giroconti in uscita,
considerando solo i movimenti con data uguale o successiva alla data del saldo iniziale.

#### Scenario: Calcolo saldo
- **WHEN** "Conto corrente" ha saldo iniziale 1.000,00 €, un'entrata di 2.000,00 €,
  un'uscita di 300,00 € e un giroconto in uscita di 100,00 €
- **THEN** il saldo corrente di "Conto corrente" è 2.600,00 €

#### Scenario: Movimenti precedenti al saldo iniziale
- **WHEN** esiste un movimento con data anteriore alla data del saldo iniziale
- **THEN** quel movimento non incide sul saldo corrente

#### Scenario: Consultazione saldi
- **WHEN** l'utente apre Impostazioni → Modalità di pagamento
- **THEN** vede il saldo corrente accanto a ciascuna modalità e il totale complessivo
