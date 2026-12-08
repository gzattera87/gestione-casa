# soglie-spesa Specification

## Purpose

Permette di fissare per ogni categoria di uscita fino a quattro soglie di spesa, mensili o
annuali, e avvisa quando un'uscita porta la spesa del periodo al livello di avviso scelto.

## Requirements

### Requirement: Soglie di una categoria di uscita
Ogni membro MUST poter definire per una categoria di uscita da 0 a 4 soglie di spesa. Ogni
soglia ha periodo (Mensile o Annuale), importo in EUR maggiore di zero con al massimo 2
decimali e percentuale di avviso intera da 1 a 100. Le soglie si leggono e si salvano
insieme alla categoria; salvare la categoria sostituisce l'intero elenco delle sue soglie.

#### Scenario: Definizione soglie
- **WHEN** l'utente salva "Spesa alimentare" con le soglie Mensile 300 € avviso 80%,
  Mensile 400 € avviso 100% e Annuale 3.000 € avviso 90%
- **THEN** il sistema salva le tre soglie, ciascuna con un `Id` numerico generato
- **AND** la lettura della categoria restituisce le tre soglie

#### Scenario: Più di quattro soglie
- **WHEN** l'utente salva una categoria con 5 soglie
- **THEN** il sistema risponde 400 e non modifica le soglie esistenti

#### Scenario: Valori non validi
- **WHEN** una soglia ha importo 0, oppure percentuale di avviso 0 o 120
- **THEN** il sistema risponde 400 con un ProblemDetails che indica la soglia non valida

#### Scenario: Rimozione di tutte le soglie
- **WHEN** l'utente salva la categoria con un elenco di soglie vuoto
- **THEN** la categoria non ha più soglie e non genera avvisi

#### Scenario: Percentuale proposta
- **WHEN** l'utente aggiunge una soglia nel modulo della categoria
- **THEN** l'app propone periodo Mensile e percentuale di avviso 80%

### Requirement: Soglie solo per categorie di uscita
Il sistema MUST rifiutare soglie su una categoria di tipo Entrata.

#### Scenario: Soglia su entrata
- **WHEN** l'utente salva la categoria "Stipendio" di tipo Entrata con una soglia
- **THEN** il sistema risponde 400

#### Scenario: Cambio tipo con soglie
- **WHEN** l'utente cambia in Entrata il tipo di una categoria di uscita senza movimenti
  e invia ancora le sue soglie
- **THEN** il sistema risponde 400; inviando un elenco vuoto il cambio di tipo è accettato

### Requirement: Spesa del periodo
La spesa di una soglia SHALL essere la somma delle uscite della categoria con data nel
periodo che contiene la data del movimento salvato: il mese solare per le soglie mensili,
l'anno solare per quelle annuali. Entrate e giroconti MUST essere esclusi; le uscite create
dal pagamento di una bolletta sono incluse.

#### Scenario: Soglia mensile
- **WHEN** a marzo 2027 "Spesa alimentare" ha uscite per 200 € e l'utente registra un'uscita
  di 50 € datata 20/03/2027
- **THEN** la spesa della soglia mensile è 250 €
- **AND** le uscite di febbraio non sono conteggiate

#### Scenario: Movimento retrodatato
- **WHEN** l'utente registra il 02/04/2027 un'uscita datata 28/03/2027
- **THEN** la spesa della soglia mensile è quella di marzo 2027

### Requirement: Avvisi al salvataggio
Quando si crea o modifica un'uscita con categoria, o si paga una bolletta, la risposta
SHALL contenere un avviso per ogni soglia della categoria la cui spesa del periodo, dopo il
salvataggio, è almeno pari a importo × percentuale di avviso. Gli avvisi MUST NOT bloccare
il salvataggio. Senza soglie raggiunte l'elenco degli avvisi è vuoto.

#### Scenario: Livello di avviso raggiunto
- **WHEN** la soglia mensile è 300 € con avviso 80%, a marzo la spesa era 200 € e l'utente
  registra un'uscita di 50 €
- **THEN** il movimento è salvato
- **AND** la risposta contiene un avviso con categoria, periodo Mensile, importo soglia 300 €,
  spesa 250 € e percentuale raggiunta 83%

#### Scenario: Soglia superata
- **WHEN** la stessa soglia ha già 290 € di spesa e l'utente registra un'uscita di 30 €
- **THEN** la risposta contiene un avviso marcato come superato (spesa 320 €, 106%: la percentuale è arrotondata per difetto)

#### Scenario: Sotto il livello di avviso
- **WHEN** dopo il salvataggio la spesa del mese è 200 € su una soglia di 300 € con avviso 80%
- **THEN** la risposta non contiene avvisi

#### Scenario: Più soglie raggiunte
- **WHEN** un'uscita fa raggiungere sia il livello della soglia mensile sia quello della
  soglia annuale
- **THEN** la risposta contiene due avvisi, uno per soglia

#### Scenario: Entrata o giroconto
- **WHEN** l'utente salva un'entrata o un giroconto
- **THEN** la risposta non contiene avvisi soglia

#### Scenario: Pagamento bolletta
- **WHEN** la categoria "Utenze" ha una soglia mensile di 150 € avviso 100% e il pagamento di
  una bolletta porta le uscite "Utenze" del mese a 160 €
- **THEN** la bolletta è pagata e la risposta contiene l'avviso di soglia superata

### Requirement: Avviso mostrato all'utente
L'app SHALL mostrare gli avvisi ricevuti dopo il salvataggio di un movimento o il pagamento
di una bolletta con un messaggio di warning non bloccante che indica categoria, periodo,
spesa e soglia.

#### Scenario: Toast di avviso
- **WHEN** il salvataggio di un'uscita restituisce un avviso per la soglia mensile di
  "Spesa alimentare"
- **THEN** l'app chiude il modulo e mostra "Spesa alimentare: 250,00 € su 300,00 € questo
  mese (83%)" come warning

### Requirement: Isolamento soglie tra abitazioni
Le soglie MUST essere visibili e modificabili solo dai membri dell'abitazione della
categoria, e gli avvisi MUST considerare solo movimenti della stessa abitazione.

#### Scenario: Categoria di un'altra abitazione
- **WHEN** un membro di "Casa Milano" salva le soglie sull'Id di una categoria di "Casa al mare"
  nella rotta di "Casa Milano"
- **THEN** il sistema risponde 404 e non modifica nulla

#### Scenario: Spesa di un'altra abitazione
- **WHEN** "Casa al mare" ha uscite in una propria categoria omonima "Spesa alimentare"
- **THEN** quelle uscite non contribuiscono alla spesa delle soglie di "Casa Milano"
