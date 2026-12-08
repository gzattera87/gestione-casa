# Spec Delta

## ADDED Requirements

### Requirement: Importo nascosto nell'elenco
Ogni membro MUST poter indicare per una categoria, di entrata o di uscita, se l'importo dei suoi
movimenti va nascosto nell'elenco dei movimenti ("Nascondi importo"). Il valore predefinito è
falso, anche per le categorie esistenti e per quelle di sistema. La categoria SHALL restituire il
valore impostato, e la richiesta che lo omette SHALL salvarlo come falso.

#### Scenario: Attivazione
- **WHEN** l'utente attiva "Nascondi importo" sulla categoria di entrata "Stipendio"
- **THEN** il sistema salva la categoria e la restituisce con `importoNascosto` vero

#### Scenario: Disattivazione
- **WHEN** l'utente salva "Stipendio" con "Nascondi importo" spento
- **THEN** la categoria è restituita con `importoNascosto` falso

#### Scenario: Categorie esistenti
- **WHEN** l'aggiornamento viene installato su un'abitazione con categorie già create
- **THEN** tutte le categorie hanno `importoNascosto` falso

#### Scenario: Richiesta senza il campo
- **WHEN** un client crea una categoria senza indicare `importoNascosto`
- **THEN** il sistema la salva con `importoNascosto` falso

#### Scenario: Categoria di sistema
- **WHEN** l'utente attiva "Nascondi importo" sulla categoria di sistema "Utenze"
- **THEN** il sistema la accetta, come per la modalità e il fornitore abituali

#### Scenario: Modulo della categoria
- **WHEN** l'utente apre il modulo di una categoria
- **THEN** trova l'interruttore "Nascondi importo nell'elenco movimenti", acceso o spento secondo
  la categoria

#### Scenario: Categoria di un'altra abitazione
- **WHEN** un utente che non è membro di "Casa al mare" prova a modificare "Nascondi importo" su una
  categoria di "Casa al mare"
- **THEN** il sistema risponde 404 e non salva nulla
