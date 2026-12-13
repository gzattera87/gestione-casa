# lista-spesa Specification

## Purpose

Permettere ai membri di un'abitazione di tenere una o più liste della spesa condivise, spuntare gli articoli acquistati, stampare la lista in PDF con caselle da spuntare a penna e inviarla via WhatsApp.

## Requirements

### Requirement: Liste della spesa dell'abitazione
Ogni membro dell'abitazione MUST poter creare, rinominare ed eliminare liste della spesa. Il nome è obbligatorio (max 50 caratteri, spazi iniziali e finali ignorati) e MUST essere unico nell'abitazione senza distinzione di maiuscole. Le liste sono condivise: tutti i membri dell'abitazione vedono e modificano le stesse liste.

#### Scenario: Creazione di una lista
- **WHEN** Mario crea la lista "Supermercato" nell'abitazione "Casa Milano"
- **THEN** il sistema salva la lista con un `Id` numerico generato
- **AND** Anna, membro di "Casa Milano", la vede nell'elenco delle liste

#### Scenario: Nome duplicato
- **WHEN** esiste la lista "Supermercato" e l'utente crea o rinomina una lista come "supermercato "
- **THEN** il sistema risponde 409 e non salva nulla

#### Scenario: Nome mancante
- **WHEN** l'utente crea una lista con nome vuoto o di soli spazi
- **THEN** il sistema risponde 400 indicando il campo `nome`

#### Scenario: Eliminazione di una lista
- **WHEN** l'utente elimina la lista "Ferramenta" che contiene 4 articoli
- **THEN** il sistema elimina la lista e i suoi articoli

### Requirement: Elenco delle liste
L'elenco delle liste MUST essere ordinato per nome e indicare per ogni lista il numero di articoli da acquistare e il numero totale di articoli.

#### Scenario: Conteggi nell'elenco
- **WHEN** la lista "Supermercato" ha 5 articoli, di cui 2 acquistati
- **THEN** l'elenco mostra "Supermercato" con 3 da acquistare su 5

### Requirement: Articoli della lista
Ogni membro MUST poter aggiungere, modificare ed eliminare gli articoli di una lista. Un articolo ha nome obbligatorio (max 80 caratteri), quantità opzionale a testo libero (max 30 caratteri) e nota opzionale (max 200 caratteri). Un articolo nuovo è da acquistare.

#### Scenario: Aggiunta di un articolo
- **WHEN** Anna aggiunge "Latte" con quantità "2 l" e nota "parzialmente scremato" alla lista "Supermercato"
- **THEN** il sistema salva l'articolo come da acquistare, con Anna come autrice

#### Scenario: Nome articolo mancante
- **WHEN** l'utente aggiunge un articolo con nome vuoto o di soli spazi
- **THEN** il sistema risponde 400 indicando il campo `nome`

#### Scenario: Quantità troppo lunga
- **WHEN** l'utente indica una quantità di più di 30 caratteri
- **THEN** il sistema risponde 400 indicando il campo `quantita`

### Requirement: Nessun articolo duplicato da acquistare
Il sistema MUST rifiutare con 409 l'aggiunta o la rinomina di un articolo quando nella stessa lista c'è già un articolo da acquistare con lo stesso nome, senza distinzione di maiuscole e ignorando gli spazi iniziali e finali. Un articolo omonimo già acquistato non blocca l'aggiunta.

#### Scenario: Articolo già in lista
- **WHEN** "Latte" è da acquistare in "Supermercato" e Mario aggiunge "latte"
- **THEN** il sistema risponde 409 "Latte è già nella lista" e non crea un secondo articolo

#### Scenario: Omonimo già acquistato
- **WHEN** "Latte" in "Supermercato" è acquistato e Mario aggiunge "Latte"
- **THEN** il sistema crea un nuovo articolo "Latte" da acquistare

#### Scenario: Stesso nome in un'altra lista
- **WHEN** "Colla" è da acquistare in "Ferramenta" e l'utente aggiunge "Colla" a "Supermercato"
- **THEN** il sistema crea l'articolo

### Requirement: Articolo acquistato
Ogni membro MUST poter marcare un articolo come acquistato e riportarlo a da acquistare. Il sistema SHALL registrare chi l'ha marcato acquistato e quando, e azzerare questi dati quando torna da acquistare.

#### Scenario: Spunta di un articolo
- **WHEN** Mario marca "Latte" come acquistato
- **THEN** l'articolo risulta acquistato da Mario con data e ora della spunta
- **AND** Anna, aprendo la lista, lo vede acquistato

#### Scenario: Annullamento della spunta
- **WHEN** Mario riporta "Latte" a da acquistare
- **THEN** l'articolo risulta da acquistare senza autore né data dell'acquisto

#### Scenario: Riporto a da acquistare con omonimo
- **WHEN** "Latte" acquistato viene riportato a da acquistare mentre nella lista c'è già un altro "Latte" da acquistare
- **THEN** il sistema risponde 409 e l'articolo resta acquistato

### Requirement: Ordine degli articoli
Nel dettaglio di una lista gli articoli da acquistare MUST comparire per primi, nell'ordine di inserimento, seguiti dagli articoli acquistati, mostrati barrati, dal più recente al meno recente.

#### Scenario: Lista con articoli acquistati
- **WHEN** la lista contiene "Pane", "Latte", "Uova" (inseriti in quest'ordine) e "Pane" viene marcato acquistato
- **THEN** il dettaglio mostra "Latte", "Uova" e poi "Pane" barrato

### Requirement: Rimozione degli articoli acquistati
Ogni membro MUST poter rimuovere in un'unica operazione tutti gli articoli acquistati di una lista, dopo una conferma; gli articoli da acquistare MUST restare invariati.

#### Scenario: Svuotamento dopo la spesa
- **WHEN** la lista ha 3 articoli acquistati e 2 da acquistare e l'utente conferma "Rimuovi acquistati"
- **THEN** la lista contiene solo i 2 articoli da acquistare

#### Scenario: Nessun acquistato
- **WHEN** la lista non ha articoli acquistati
- **THEN** il comando "Rimuovi acquistati" non è disponibile

### Requirement: Stampa della lista in PDF
L'app MUST generare sul dispositivo un PDF formato A4 della lista con il nome della lista, la data di stampa e gli articoli da acquistare nell'ordine della lista, ognuno preceduto da una casella vuota da spuntare a mano e seguito da quantità e nota. Gli articoli acquistati MUST NOT comparire. Il PDF SHALL poter essere condiviso con il foglio di condivisione del dispositivo o, dove non disponibile, scaricato.

#### Scenario: Stampa della lista
- **WHEN** l'utente sceglie "Stampa PDF" sulla lista "Supermercato" con "Latte" (2 l) da acquistare e "Pane" acquistato
- **THEN** l'app produce il file "Lista spesa - Supermercato.pdf" con il titolo "Supermercato", la data di oggi e la riga "☐ Latte — 2 l"
- **AND** "Pane" non compare nel PDF

#### Scenario: Lista lunga
- **WHEN** la lista contiene 80 articoli da acquistare
- **THEN** il PDF prosegue su più pagine senza tagliare righe a metà

#### Scenario: Lista senza articoli da acquistare
- **WHEN** tutti gli articoli della lista sono acquistati o la lista è vuota
- **THEN** il comando "Stampa PDF" non è disponibile

### Requirement: Condivisione via WhatsApp
L'app MUST aprire WhatsApp (app o web) con un messaggio già compilato che contiene il nome della lista e un elenco degli articoli da acquistare, uno per riga, con quantità e nota; l'utente sceglie il destinatario in WhatsApp. Gli articoli acquistati MUST NOT comparire.

#### Scenario: Invio della lista
- **WHEN** l'utente sceglie "Condividi su WhatsApp" sulla lista "Supermercato" con "Latte" (2 l, nota "scremato") e "Uova" da acquistare
- **THEN** WhatsApp si apre con il testo:
  "🛒 Supermercato" seguito dalle righe "☐ Latte — 2 l (scremato)" e "☐ Uova"

#### Scenario: Lista senza articoli da acquistare
- **WHEN** la lista non ha articoli da acquistare
- **THEN** il comando "Condividi su WhatsApp" non è disponibile

### Requirement: Isolamento tra abitazioni
Liste e articoli MUST appartenere a un'abitazione e MUST essere accessibili solo ai suoi membri. Un utente non membro MUST ricevere 404; un articolo MUST essere letto o modificato solo tramite una lista della stessa abitazione.

#### Scenario: Utente non membro
- **WHEN** un utente che non è membro di "Casa Milano" legge le liste di "Casa Milano"
- **THEN** il sistema risponde 404

#### Scenario: Lista di un'altra abitazione
- **WHEN** un membro di "Casa al mare" aggiunge un articolo indicando, nella rotta di "Casa al mare", l'Id di una lista di "Casa Milano"
- **THEN** il sistema risponde 404 e non crea l'articolo

#### Scenario: Articolo di un'altra lista
- **WHEN** l'utente modifica un articolo indicando una lista diversa da quella a cui l'articolo appartiene
- **THEN** il sistema risponde 404 e l'articolo resta invariato
