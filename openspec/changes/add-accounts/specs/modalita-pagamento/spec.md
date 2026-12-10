## MODIFIED Requirements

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

### Requirement: Modalità iniziali
Alla creazione di un'abitazione il sistema SHALL creare le modalità "Conto corrente" (Conto,
predefinita, collegata al conto iniziale "Conto corrente") e "Contanti" (Contanti, senza conto).

#### Scenario: Nuova abitazione
- **WHEN** viene creata un'abitazione
- **THEN** esistono le modalità "Conto corrente" e "Contanti"
- **AND** "Conto corrente" è la predefinita ed è collegata al conto "Conto corrente"
- **AND** "Contanti" non è collegata ad alcun conto

## REMOVED Requirements

### Requirement: Carta collegata a un conto
**Reason**: Sostituito dal collegamento facoltativo di qualunque modalità a un conto
dell'anagrafica Conti (capability `conti`).
**Migration**: Le carte addebitate su una modalità di tipo Conto sono collegate al conto
generato da quella modalità; il campo `contoAddebitoId` è sostituito da `contoId`.

### Requirement: Saldo corrente per modalità
**Reason**: Il saldo appartiene ai conti, che sommano i movimenti di tutte le modalità
collegate (capability `conti`, requisito "Saldo corrente per conto").
**Migration**: Saldo iniziale e data delle modalità di tipo Conto passano al conto generato;
`GET /modalita-pagamento/saldi` è sostituito da `GET /conti/saldi`. Le modalità non collegate
a un conto non hanno più saldo.
