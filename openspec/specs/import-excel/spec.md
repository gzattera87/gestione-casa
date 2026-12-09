# import-excel Specification

## Purpose

Inserire molte entrate e uscite insieme scaricando un modello Excel dell'abitazione,
compilandolo e ricaricandolo, con anteprima, validazione e conferma.

## Requirements

### Requirement: Modello Excel dell'abitazione
Ogni membro MUST poter scaricare un file `.xlsx` modello con le colonne Data, Tipo,
Importo, Categoria, Modalità di pagamento, Fornitore e Descrizione. Le celle di Tipo,
Categoria, Modalità e Fornitore SHALL proporre come menu a tendina i valori attivi
dell'abitazione corrente. Il file SHALL contenere un foglio di istruzioni.

#### Scenario: Scarico del modello
- **WHEN** l'utente sceglie "Importa da Excel" e tocca "Scarica il modello"
- **THEN** riceve un file `.xlsx` con l'intestazione delle sette colonne e le istruzioni

#### Scenario: Menu a tendina aggiornati
- **WHEN** l'abitazione ha la categoria "Spesa alimentare" attiva e "Vecchia" disattivata
- **THEN** il menu Categoria del modello propone "Spesa alimentare" e non "Vecchia"

#### Scenario: Abitazione non accessibile
- **WHEN** un utente non membro richiede il modello di un'abitazione
- **THEN** il sistema risponde 404

### Requirement: Anteprima con validazione
Caricando un file compilato, il sistema SHALL restituire un'anteprima riga per riga senza
registrare nulla. Ogni riga SHALL avere stato Valida, Errore (con i motivi) o Possibile
duplicato. Le regole di validità sono quelle dei movimenti: data valida, importo positivo
con al massimo due decimali, tipo Entrata o Uscita, categoria attiva dello stesso tipo,
modalità attiva, fornitore attivo se indicato, descrizione di al massimo 200 caratteri.
Categoria, modalità e fornitore sono riconosciuti per nome, senza distinzione di
maiuscole/minuscole e spazi ai bordi. Le righe completamente vuote sono ignorate.

#### Scenario: File valido
- **WHEN** l'utente carica un file con 12 righe corrette
- **THEN** l'anteprima mostra 12 righe Valide con il totale di entrate e di uscite
- **AND** nessun movimento è stato ancora creato

#### Scenario: Riga con errori
- **WHEN** una riga ha categoria "Inesistente" e importo -5
- **THEN** l'anteprima indica per quella riga il numero di riga del file e i due motivi

#### Scenario: Categoria di tipo diverso
- **WHEN** una riga di tipo Uscita ha una categoria di tipo Entrata
- **THEN** la riga è in Errore

#### Scenario: Data e importo letti come in Excel
- **WHEN** le celle Data e Importo contengono una vera data e un vero numero di Excel, oppure
  testo nel formato `gg/mm/aaaa` e `1.234,50`
- **THEN** il sistema li interpreta correttamente

#### Scenario: Possibile duplicato
- **WHEN** una riga ha stessa data, importo, modalità e categoria di un movimento esistente
- **THEN** la riga è segnalata come Possibile duplicato e deselezionata per l'importazione

#### Scenario: File non valido
- **WHEN** l'utente carica un file che non è `.xlsx`, oltre 1 MB, senza le intestazioni attese
  o con più di 500 righe
- **THEN** il sistema risponde 400 con il motivo e non mostra anteprima

### Requirement: Conferma dell'importazione
L'utente MUST poter confermare l'importazione solo se nessuna riga è in Errore. La conferma
SHALL registrare in un'unica transazione tutte le righe selezionate come movimenti
dell'abitazione, con l'utente che importa come autore e senza ripartizione. Il sistema
SHALL rivalidare ogni riga alla conferma. Se una riga non è valida, nulla viene registrato.

#### Scenario: Conferma
- **WHEN** l'utente conferma l'anteprima di 12 righe valide
- **THEN** il sistema crea 12 movimenti e mostra l'esito "12 movimenti importati"
- **AND** i movimenti compaiono nei mesi corrispondenti con i totali aggiornati

#### Scenario: Conferma bloccata da errori
- **WHEN** l'anteprima contiene almeno una riga in Errore
- **THEN** il pulsante di conferma è disabilitato e l'utente può correggere il file e ricaricarlo

#### Scenario: Anagrafica disattivata nel frattempo
- **WHEN** tra anteprima e conferma una categoria usata dalle righe viene disattivata
- **THEN** la conferma risponde 400 con le righe interessate e non registra nulla

#### Scenario: Duplicati inclusi consapevolmente
- **WHEN** l'utente seleziona un Possibile duplicato e conferma
- **THEN** il movimento viene creato come gli altri

#### Scenario: Nessuna riga selezionata
- **WHEN** l'utente deseleziona tutte le righe
- **THEN** la conferma non è disponibile

### Requirement: Riservatezza e disponibilità
Il file caricato SHALL NOT essere conservato dal sistema oltre l'elaborazione della
richiesta, e i log non SHALL contenere importi o descrizioni. L'importazione richiede
connessione e non è disponibile offline.

#### Scenario: Offline
- **WHEN** l'utente è offline e apre "Importa da Excel"
- **THEN** l'app indica che l'importazione richiede la connessione
