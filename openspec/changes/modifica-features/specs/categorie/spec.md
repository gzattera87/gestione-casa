# Spec Delta

## ADDED Requirements

### Requirement: Modalità di pagamento abituale della categoria
Ogni membro MUST poter indicare per una categoria, di entrata o di uscita, una modalità di
pagamento abituale opzionale, scelta tra le modalità attive dell'abitazione. La categoria
restituisce Id e nome della modalità abituale. Una modalità disattivata già associata resta
accettata in modifica, ma non si può associare ex novo.

#### Scenario: Associazione modalità
- **WHEN** l'utente imposta "Bancomat" come modalità abituale di "Spesa alimentare"
- **THEN** il sistema salva l'associazione e la categoria riporta `modalitaPagamentoId` e
  `modalitaPagamentoNome` "Bancomat"

#### Scenario: Rimozione modalità
- **WHEN** l'utente salva la categoria senza modalità abituale
- **THEN** la categoria non ha più una modalità abituale

#### Scenario: Modalità disattivata
- **WHEN** l'utente associa a una categoria una modalità disattivata non già associata
- **THEN** il sistema risponde 400 indicando il campo `modalitaPagamentoId`

#### Scenario: Modalità di un'altra abitazione
- **WHEN** l'utente associa a una categoria di "Casa Milano" l'Id di una modalità di "Casa al mare"
- **THEN** il sistema risponde 400 e non salva nulla

#### Scenario: Categoria di sistema
- **WHEN** l'utente imposta una modalità abituale per la categoria di sistema "Utenze"
- **THEN** il sistema la accetta, come per nome, icona e colore

### Requirement: Soglie nel modulo della categoria
Il modulo di una categoria di uscita SHALL permettere di aggiungere, modificare e togliere
fino a 4 soglie di spesa (periodo, importo, percentuale di avviso); per le categorie di
entrata la sezione soglie MUST NOT essere mostrata.

#### Scenario: Aggiunta soglia
- **WHEN** l'utente apre "Spesa alimentare" e tocca "Aggiungi soglia"
- **THEN** compare una nuova soglia Mensile con avviso 80% e importo da inserire

#### Scenario: Limite raggiunto
- **WHEN** la categoria ha già 4 soglie
- **THEN** il comando "Aggiungi soglia" non è disponibile

#### Scenario: Categoria di entrata
- **WHEN** l'utente apre il modulo di "Stipendio" di tipo Entrata
- **THEN** il modulo non mostra la sezione soglie
