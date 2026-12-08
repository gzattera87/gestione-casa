# Spec Delta

## MODIFIED Requirements

### Requirement: Inserimento rapido
L'app SHALL proporre data odierna e modalità predefinita nel modulo di nuovo
movimento, con tipo Uscita preselezionato. Scegliendo una categoria con una modalità
abituale attiva, l'app SHALL proporre quella modalità, salvo che l'utente abbia già
scelto la modalità a mano.

#### Scenario: Apertura modulo
- **WHEN** l'utente tocca il pulsante "+"
- **THEN** il modulo ha tipo Uscita, data di oggi, modalità predefinita e il focus sull'importo

#### Scenario: Modalità proposta dalla categoria
- **WHEN** nel nuovo movimento l'utente sceglie "Spesa alimentare", che ha "Bancomat" come
  modalità abituale
- **THEN** la modalità diventa "Bancomat"

#### Scenario: Cambio categoria
- **WHEN** l'utente sceglie poi "Svago", che non ha modalità abituale
- **THEN** la modalità torna la predefinita dell'abitazione

#### Scenario: Scelta manuale prevale
- **WHEN** l'utente ha già scelto "Contanti" e poi sceglie "Spesa alimentare"
- **THEN** la modalità resta "Contanti"

#### Scenario: Modifica di un movimento esistente
- **WHEN** l'utente cambia la categoria di un movimento già registrato
- **THEN** la modalità del movimento non cambia

#### Scenario: Modalità abituale disattivata
- **WHEN** la modalità abituale della categoria scelta è disattivata
- **THEN** l'app propone la predefinita dell'abitazione
