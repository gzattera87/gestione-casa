## MODIFIED Requirements

### Requirement: Chi ha pagato un'uscita
Con la ripartizione attiva, ogni uscita con data uguale o successiva a quella di inizio
SHALL avere un pagatore, membro attuale dell'abitazione, oppure nessuno (spesa pagata con
soldi comuni, che non si divide). Se il client non lo indica, il sistema MUST proporre il
titolare della modalità di pagamento, se è un membro attuale; se la modalità non ha titolare,
l'unico intestatario del conto collegato, se è un membro attuale; altrimenti nessuno.

#### Scenario: Carta personale
- **WHEN** Anna registra un'uscita di 60 € con "Carta Anna", di cui è titolare, senza indicare il pagatore
- **THEN** il pagatore è Anna

#### Scenario: Conto cointestato
- **WHEN** Mario registra un'uscita con "Conto comune", senza titolare
- **THEN** l'uscita non ha pagatore e non entra nei saldi tra i membri

#### Scenario: Modalità senza titolare su conto personale
- **WHEN** Mario registra un'uscita con "Bonifico", senza titolare e collegata a "Conto Anna" che ha Anna come unica intestataria, senza indicare il pagatore
- **THEN** il pagatore è Anna

#### Scenario: Modalità senza titolare su conto cointestato
- **WHEN** Mario registra un'uscita con "Bonifico famiglia", senza titolare e collegata a "Conto famiglia" intestato a Mario e Anna
- **THEN** l'uscita non ha pagatore

#### Scenario: Titolare della modalità prevale sul conto
- **WHEN** Anna registra un'uscita con "Bancomat Anna", di cui è titolare, collegata a "Conto famiglia" intestato a Mario e Anna
- **THEN** il pagatore è Anna

#### Scenario: Pagatore indicato a mano
- **WHEN** Mario registra un'uscita con "Carta Anna" indicando sé stesso come pagatore
- **THEN** il pagatore è Mario

#### Scenario: Pagatore non membro
- **WHEN** il client indica come pagatore un utente che non è membro dell'abitazione
- **THEN** il sistema risponde 400

#### Scenario: Uscita precedente alla data di inizio
- **WHEN** la ripartizione vale dal 01/01/2027 e si registra un'uscita datata 20/12/2026
- **THEN** l'uscita non entra nei saldi

#### Scenario: Bolletta pagata
- **WHEN** Anna paga la bolletta del gas con "Carta Anna"
- **THEN** l'uscita creata ha Anna come pagatore ed è divisa secondo le quote
