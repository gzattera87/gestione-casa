# modalita-pagamento Specification

## Purpose
Descrivere i mezzi con cui l'abitazione incassa e paga (conti, carte, contanti, portafogli digitali), con titolare, conto collegato opzionale e modalità predefinita. Le modalità non hanno un saldo proprio: il saldo è calcolato sul conto a cui sono collegate (capability `conti`).

## Requirements

### Requirement: Gestione modalità di pagamento
Ogni membro MUST poter creare, modificare e consultare le modalità di pagamento
dell'abitazione. Ogni modalità ha nome, tipo (Conto, Carta, Contanti,
PortafoglioDigitale, Altro), titolare opzionale (un membro dell'abitazione),
conto collegato opzionale (un conto dell'abitazione), icona opzionale, ordine.
La modalità non ha un saldo proprio: il saldo è del conto a cui è collegata.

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
- **WHEN** l'utente vuole indicare il saldo iniziale di "Conto BancaX"
- **THEN** lo indica sul conto "Conto BancaX" nell'anagrafica Conti e non sulla modalità

#### Scenario: Conto collegato
- **WHEN** l'utente crea "Bancomat Mario" di tipo Carta collegata al conto "Conto BancaX"
- **THEN** il sistema salva il collegamento e la modalità mostra "Conto BancaX" come conto

#### Scenario: Conto collegato per tipi diversi da Carta
- **WHEN** l'utente collega "Satispay" (PortafoglioDigitale) al conto "Conto Anna"
- **THEN** il sistema salva il collegamento

#### Scenario: Conto di un'altra abitazione
- **WHEN** in "Casa Milano" si indica come conto della modalità l'Id di un conto di "Casa al mare"
- **THEN** il sistema risponde 400

#### Scenario: Saldo iniziale non più accettato
- **WHEN** il client invia una modalità con i campi `saldoIniziale` o `dataSaldoIniziale`
- **THEN** il sistema ignora quei campi e la modalità restituita non li contiene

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
predefinita, collegata al conto iniziale "Conto corrente") e "Contanti" (Contanti, senza conto).

#### Scenario: Nuova abitazione
- **WHEN** viene creata un'abitazione
- **THEN** esistono le modalità "Conto corrente" e "Contanti"
- **AND** "Conto corrente" è la predefinita ed è collegata al conto "Conto corrente"
- **AND** "Contanti" non è collegata ad alcun conto

### Requirement: Isolamento modalità tra abitazioni
Il sistema MUST rendere le modalità visibili e modificabili solo dai membri dell'abitazione a cui appartengono.

#### Scenario: Modalità di un'altra abitazione
- **WHEN** un membro di "Casa Milano" modifica, nella rotta di "Casa Milano", una modalità di "Casa al mare"
- **THEN** il sistema risponde 404
