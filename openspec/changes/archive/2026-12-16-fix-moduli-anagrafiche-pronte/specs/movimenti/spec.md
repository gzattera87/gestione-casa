# Spec Delta

## ADDED Requirements

### Requirement: Modulo del movimento con anagrafiche pronte
Il modulo del movimento SHALL aprirsi solo dopo che l'abitazione corrente è nota e le sue anagrafiche sono state lette, dal server o dal dispositivo, anche se l'utente lo richiede prima. Le richieste ripetute durante l'attesa MUST aprire un solo modulo.

#### Scenario: «+» premuto prima del caricamento
- **WHEN** l'utente preme «+» mentre profilo e abitazioni sono ancora in arrivo
- **THEN** il modulo si apre appena le anagrafiche sono lette, con la modalità predefinita selezionata

#### Scenario: Pressioni ripetute
- **WHEN** l'utente preme «+» due volte durante l'attesa
- **THEN** si apre un solo modulo

#### Scenario: Lettura delle anagrafiche fallita
- **WHEN** la lettura delle anagrafiche fallisce
- **THEN** l'app mostra l'errore e il modulo si apre comunque, come oggi

#### Scenario: Isolamento tra abitazioni
- **WHEN** l'utente passa a un'altra abitazione e preme subito «+»
- **THEN** il modulo propone solo categorie, modalità e fornitori della nuova abitazione
