# Spec Delta

## ADDED Requirements

### Requirement: Moduli delle bollette con anagrafiche pronte
I moduli di bolletta e di pagamento SHALL aprirsi solo dopo che l'abitazione corrente è nota e utenze, modalità e categorie sono state lette, dal server o dal dispositivo, anche se l'utente li richiede prima. Le richieste ripetute durante l'attesa MUST aprire un solo modulo.

#### Scenario: Nuova bolletta richiesta prima del caricamento
- **WHEN** l'abitazione ha una sola utenza attiva e l'utente preme «+» mentre le utenze sono ancora in arrivo
- **THEN** il modulo si apre appena sono lette, con quell'utenza selezionata

#### Scenario: Pressioni ripetute
- **WHEN** l'utente preme «+» due volte durante l'attesa
- **THEN** si apre un solo modulo

#### Scenario: Pagamento richiesto subito
- **WHEN** l'utente chiede di pagare una bolletta prima che le modalità siano lette
- **THEN** il modulo di pagamento si apre con le modalità disponibili e quella abituale proposta

#### Scenario: Isolamento tra abitazioni
- **WHEN** l'utente passa a un'altra abitazione e preme subito «+»
- **THEN** il modulo propone solo le utenze della nuova abitazione
