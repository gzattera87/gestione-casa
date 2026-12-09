# lettura-bollette Specification

## Purpose

Precompilare il modulo di nuova bolletta leggendo sul dispositivo una foto o un PDF
del documento, senza conservarlo né inviarlo, così che al membro resti solo da
controllare e confermare i dati proposti.

## Requirements

### Requirement: Acquisizione del documento
Dal modulo di nuova bolletta il membro MUST poter acquisire il documento scattando una foto
con la fotocamera del dispositivo oppure scegliendo un file PDF o un'immagine
(JPEG, PNG, WebP) dalla memoria del dispositivo.

#### Scenario: Foto con la fotocamera
- **WHEN** l'utente sceglie "Scansiona con la fotocamera" e scatta una foto
- **THEN** il sistema legge la foto e propone i dati trovati nel modulo

#### Scenario: Upload di un PDF
- **WHEN** l'utente sceglie "Carica PDF" e seleziona il PDF di una bolletta
- **THEN** il sistema legge il PDF e propone i dati trovati nel modulo

#### Scenario: Formato non supportato
- **WHEN** l'utente seleziona un file che non è PDF né JPEG, PNG o WebP
- **THEN** il sistema lo rifiuta con un messaggio chiaro e il modulo resta invariato

#### Scenario: File troppo grande
- **WHEN** l'utente seleziona un file di dimensione superiore a 20 MB
- **THEN** il sistema lo rifiuta con un messaggio chiaro e il modulo resta invariato

### Requirement: Il documento non viene conservato né inviato
Il documento acquisito MUST essere letto esclusivamente sul dispositivo dell'utente. Il
sistema MUST NOT inviarlo al backend né a servizi esterni e MUST NOT salvarlo, né in
modo permanente né in cache, dopo la lettura.

#### Scenario: Nessun invio
- **WHEN** l'utente acquisisce una bolletta
- **THEN** nessuna richiesta di rete contiene il contenuto del documento o il testo letto

#### Scenario: Scarto dopo la lettura
- **WHEN** la lettura termina, con successo o con errore, oppure l'utente la annulla
- **THEN** il documento e il testo estratto vengono scartati e non restano disponibili

#### Scenario: Salvataggio della bolletta
- **WHEN** l'utente salva la bolletta precompilata
- **THEN** la richiesta contiene solo i campi del modulo, mai il documento

### Requirement: Estrazione dei dati
Il sistema SHALL estrarre dal contenuto del documento, quando riconoscibili: numero
documento, data di emissione, periodo di competenza (dal–al), consumo, importo totale da
pagare e data di scadenza. Gli importi e le date MUST essere interpretati nel formato
italiano (es. "1.234,56 €", "20/01/2027", "20 gennaio 2027").

#### Scenario: Bolletta digitale completa
- **WHEN** il PDF contiene "Totale da pagare € 118,60", "Scadenza 20/01/2027" e "Periodo di
  fatturazione dal 01/11/2026 al 31/12/2026"
- **THEN** il modulo è precompilato con importo 118,60, scadenza 20/01/2027 e periodo
  01/11/2026–31/12/2026

#### Scenario: Importo con migliaia
- **WHEN** il documento riporta "Totale fattura 1.234,56 €"
- **THEN** l'importo letto è 1234,56

#### Scenario: Più importi nel documento
- **WHEN** il documento contiene sia voci parziali (quota fissa, imposte) sia un totale da pagare
- **THEN** il sistema propone il totale da pagare e non una voce parziale

#### Scenario: Conguaglio a credito
- **WHEN** il documento riporta un importo a credito o un rimborso
- **THEN** l'importo proposto è negativo

#### Scenario: Campo non riconosciuto
- **WHEN** il documento non contiene un dato riconoscibile, ad esempio il consumo
- **THEN** il campo corrispondente resta vuoto e le altre estrazioni non sono compromesse

### Requirement: Foto e PDF scansionati
Quando il documento è una foto o un PDF privo di testo selezionabile, il sistema SHALL
leggerne il contenuto con riconoscimento ottico dei caratteri in lingua italiana,
mostrando l'avanzamento.

#### Scenario: Foto della bolletta
- **WHEN** l'utente fotografa una bolletta cartacea leggibile
- **THEN** il sistema mostra l'avanzamento della lettura e poi propone i dati riconosciuti

#### Scenario: PDF scansionato
- **WHEN** il PDF contiene solo immagini
- **THEN** il sistema lo legge con il riconoscimento ottico e propone i dati riconosciuti

#### Scenario: PDF con più pagine
- **WHEN** il PDF ha più pagine
- **THEN** il sistema legge al massimo le prime 4 pagine

#### Scenario: Annullamento
- **WHEN** l'utente annulla la lettura in corso
- **THEN** la lettura si interrompe e il modulo resta com'era

### Requirement: Precompilazione da confermare
I dati estratti SHALL precompilare il modulo di nuova bolletta senza salvare nulla. I campi
precompilati MUST essere distinguibili come "letti dal documento" e restare modificabili.
La lettura MUST NOT sovrascrivere i valori che l'utente ha già inserito.

#### Scenario: Conferma dell'utente
- **WHEN** i dati sono stati letti
- **THEN** il modulo mostra i valori proposti evidenziati e nessuna bolletta viene creata
  finché l'utente non preme Salva

#### Scenario: Valori già inseriti
- **WHEN** l'utente aveva già digitato l'importo e poi acquisisce un documento
- **THEN** l'importo digitato non viene sostituito

#### Scenario: Correzione
- **WHEN** l'utente modifica un valore precompilato
- **THEN** il campo perde l'evidenziazione e il valore salvato è quello corretto

#### Scenario: Validazione invariata
- **WHEN** i dati letti producono una bolletta non valida (es. fine periodo prima dell'inizio)
- **THEN** il modulo applica le stesse validazioni di una compilazione manuale

### Requirement: Utenza suggerita
Il sistema SHALL suggerire l'utenza della bolletta confrontando il contenuto con tipo,
fornitore e codice cliente delle utenze attive dell'abitazione, selezionandola solo quando
la corrispondenza è univoca.

#### Scenario: Corrispondenza univoca
- **WHEN** il documento cita il fornitore "EnergiaX" e una sola utenza attiva ha quel fornitore
- **THEN** il modulo seleziona quell'utenza

#### Scenario: Corrispondenza ambigua
- **WHEN** più utenze attive corrispondono al documento
- **THEN** nessuna utenza viene selezionata e l'utente la sceglie

#### Scenario: Utenza già scelta
- **WHEN** l'utente ha già selezionato un'utenza
- **THEN** la lettura non la modifica

### Requirement: Esito e errori della lettura
Il sistema SHALL informare l'utente dell'esito della lettura e MUST permettere sempre di
compilare il modulo a mano.

#### Scenario: Nessun dato riconosciuto
- **WHEN** il documento viene letto ma nessun campo è riconoscibile
- **THEN** il sistema avvisa che non è stato trovato nulla e lascia il modulo invariato

#### Scenario: Lettura non riuscita
- **WHEN** la lettura fallisce, ad esempio per un PDF protetto da password o danneggiato
- **THEN** il sistema mostra un messaggio chiaro e il modulo resta utilizzabile

#### Scenario: Motore OCR non disponibile
- **WHEN** il motore di riconoscimento non può essere caricato (primo uso senza rete)
- **THEN** il sistema avvisa che serve la connessione per la prima lettura da foto e il
  modulo resta utilizzabile; i PDF con testo selezionabile si leggono comunque

#### Scenario: Accesso alla fotocamera negato
- **WHEN** l'utente nega il permesso della fotocamera
- **THEN** il sistema lo segnala e propone "Carica PDF" come alternativa
