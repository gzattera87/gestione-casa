## MODIFIED Requirements

### Requirement: Ordinamento dei conti
L'utente SHALL poter riordinare i conti; l'elenco dei conti e i saldi MUST rispettare l'ordine scelto, poi il nome. Nei campi che scelgono un conto le voci MUST invece comparire in ordine alfabetico.

#### Scenario: Riordino
- **WHEN** l'utente trascina "Conto Anna" prima di "Conto BancaX"
- **THEN** l'elenco dei conti e dei saldi mostra "Conto Anna" per primo

#### Scenario: Campo Conto in ordine alfabetico
- **WHEN** l'utente ha ordinato a mano "Conto deposito" prima di "Conto Anna" e apre il campo Conto nella modale di una modalità di pagamento
- **THEN** il campo mostra "Conto Anna" prima di "Conto deposito"

#### Scenario: Conti di un'altra abitazione
- **WHEN** un utente non membro dell'abitazione chiede l'elenco dei suoi conti
- **THEN** il sistema risponde 404
