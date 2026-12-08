# Spec Delta

## Purpose

Registra i movimenti di un conto o di una carta importando il file CSV dell'estratto conto
della banca, con categorie proposte, senza doppioni e con l'abbinamento alle bollette.

## ADDED Requirements

### Requirement: Profili di importazione
Ogni membro MUST poter creare, modificare ed eliminare profili di importazione
dell'abitazione. Un profilo SHALL indicare nome, modalità di pagamento di destinazione,
separatore, codifica, righe da saltare, presenza dell'intestazione, colonne di data,
descrizione e importo (unica con segno, oppure addebiti e accrediti separati), formato
della data, separatore decimale e inversione del segno.

#### Scenario: Profilo per la banca
- **WHEN** l'utente crea "BancaX conto" su "Conto BancaX" con separatore `;`, data in
  colonna 0 `dd/MM/yyyy`, descrizione in colonna 2, importo in colonna 3 con virgola decimale
- **THEN** il sistema salva il profilo con un `Id` numerico generato

#### Scenario: Colonne di importo incoerenti
- **WHEN** l'utente indica sia la colonna importo sia le colonne addebito e accredito,
  oppure nessuna delle due forme
- **THEN** il sistema risponde 400

#### Scenario: Lettura grezza per scegliere le colonne
- **WHEN** l'utente carica un file nel modulo del profilo senza indicare separatore e codifica
- **THEN** l'app mostra le prime righe divise in colonne, con separatore e codifica riconosciuti
- **AND** scegliendo una colonna l'app la evidenzia nella tabella di esempio

### Requirement: Anteprima dell'importazione
Il sistema SHALL leggere un file CSV di al massimo 2 MB e 2.000 righe con il profilo scelto
e restituire, senza salvare nulla, ogni riga con data, descrizione, importo, tipo
(Uscita se l'importo è negativo o in colonna addebiti, Entrata altrimenti, salvo inversione
del segno), proposta di categoria e stato. Le righe senza data o importo leggibili MUST
essere segnalate come scartate con il motivo.

#### Scenario: Estratto conto mensile
- **WHEN** l'utente carica l'estratto di gennaio con 40 movimenti e una riga finale di saldo
- **THEN** l'anteprima contiene 40 righe da importare e una riga scartata "Data non valida"

#### Scenario: Codifica Windows-1252
- **WHEN** il file contiene "Caffè" in Windows-1252 e il profilo indica questa codifica
- **THEN** la descrizione in anteprima è "Caffè"

#### Scenario: Addebiti e accrediti separati
- **WHEN** il profilo usa le colonne Addebiti e Accrediti e una riga ha 45,30 in Addebiti
- **THEN** la riga è un'uscita di 45,30 €

#### Scenario: Carta con spese positive
- **WHEN** il profilo della carta ha l'inversione del segno e una riga vale 12,00
- **THEN** la riga è un'uscita di 12,00 €

#### Scenario: File troppo grande
- **WHEN** l'utente carica un file di 3 MB o con 2.500 righe
- **THEN** il sistema risponde 400 indicando il limite

### Requirement: Regole di categorizzazione
Ogni membro MUST poter definire regole dell'abitazione che, se la descrizione della riga
contiene un testo (senza distinzione di maiuscole e accenti), propongono una categoria
oppure un giroconto verso una modalità, ed eventualmente una descrizione. L'anteprima
SHALL applicare la regola più prioritaria e, a parità, quella con il testo più lungo.

#### Scenario: Supermercato
- **WHEN** esiste la regola "esselunga" → "Spesa alimentare" e una riga è
  "PAGAMENTO POS ESSELUNGA MILANO"
- **THEN** l'anteprima propone la categoria "Spesa alimentare"

#### Scenario: Prelievo
- **WHEN** esiste la regola "prelievo" → giroconto verso "Contanti" e una riga è
  "PRELIEVO BANCOMAT" di -100,00
- **THEN** l'anteprima propone un giroconto di 100,00 € da "Conto BancaX" a "Contanti"

#### Scenario: Ricorda la scelta
- **WHEN** nell'anteprima l'utente assegna "Svago" alla riga "NETFLIX.COM" e sceglie
  "Ricorda per NETFLIX"
- **THEN** alla conferma il sistema crea la regola "netflix" → "Svago"

#### Scenario: Categoria non coerente
- **WHEN** una regola propone una categoria di uscita e la riga è un'entrata
- **THEN** l'anteprima non propone alcuna categoria per quella riga

### Requirement: Conferma dell'importazione
Alla conferma il sistema SHALL registrare in un'unica transazione i movimenti delle righe
scelte, con la modalità del profilo, la data e l'importo della riga, la categoria o il
giroconto scelto e l'utente che importa come autore, e MUST rivalidare ogni riga come un
movimento inserito a mano. Se una riga non è valida, MUST NOT salvare nulla.

#### Scenario: Importazione riuscita
- **WHEN** l'utente conferma 38 righe con categoria
- **THEN** esistono 38 nuovi movimenti su "Conto BancaX" e l'app mostra "38 movimenti importati"

#### Scenario: Riga senza categoria
- **WHEN** l'utente conferma una riga di uscita senza categoria
- **THEN** il sistema risponde 400 indicando la riga e non registra nessun movimento

#### Scenario: Profilo con modalità disattivata
- **WHEN** la modalità del profilo è stata disattivata
- **THEN** l'anteprima e la conferma rispondono 400 invitando ad aggiornare il profilo

### Requirement: Nessuna riga importata due volte
Il sistema MUST riconoscere una riga già importata, anche da un altro file o da un altro
membro, in base a modalità, data, importo, descrizione originale e ordine delle righe
identiche nel file, e MUST NOT registrarla di nuovo. Le righe simili a movimenti non
importati (stessa modalità, tipo e importo, data entro 3 giorni) SHALL essere segnalate
come possibili duplicati e proposte non selezionate.

#### Scenario: Estratti sovrapposti
- **WHEN** l'utente importa l'estratto dal 01/01 al 31/01 e poi quello dal 25/01 al 28/02
- **THEN** le righe dal 25/01 al 31/01 risultano "Già importata" e non sono selezionabili

#### Scenario: Due spese identiche nello stesso giorno
- **WHEN** il file contiene due righe "BAR CENTRALE" di -1,20 il 10/01/2027
- **THEN** entrambe vengono importate, e reimportando il file nessuna delle due viene duplicata

#### Scenario: Spesa già inserita a mano
- **WHEN** Anna aveva registrato a mano un'uscita di 45,30 € su "Conto BancaX" il 09/01 e
  l'estratto ha una riga di -45,30 del 10/01
- **THEN** la riga è segnalata "Possibile duplicato" e non è selezionata

#### Scenario: Importazione concorrente
- **WHEN** Mario conferma un'importazione che contiene righe importate nel frattempo da Anna
- **THEN** quelle righe vengono saltate e l'esito riporta quante sono

### Requirement: Abbinamento alle bollette
Per una riga di uscita con importo uguale a una bolletta non pagata dell'abitazione e data
compresa tra 20 giorni prima e 10 giorni dopo la scadenza, l'anteprima SHALL proporre il
pagamento di quella bolletta. Confermando il pagamento il sistema MUST segnare la bolletta
come pagata con la data della riga e la modalità del profilo, come nel pagamento manuale.

#### Scenario: Addebito della bolletta
- **WHEN** la bolletta "Luce casa" di 118,60 € scade il 20/01/2027 e l'estratto ha
  "ADDEBITO SDD ENERGIAX" di -118,60 il 18/01/2027
- **THEN** l'anteprima propone "Paga bolletta Luce casa"
- **AND** confermando, la bolletta è pagata il 18/01/2027 su "Conto BancaX" con il movimento collegato

#### Scenario: Scelta di un nuovo movimento
- **WHEN** l'utente sceglie "Nuovo movimento" per quella riga
- **THEN** il sistema registra un movimento normale e la bolletta resta da pagare

### Requirement: Procedura nell'app
L'app SHALL offrire dalla scheda Movimenti la procedura "Importa estratto conto" in tre
passi (profilo e file, anteprima modificabile, esito) e in Impostazioni la gestione di
profili e regole. Il file MUST NOT essere conservato dopo l'anteprima.

#### Scenario: Riepilogo prima della conferma
- **WHEN** nell'anteprima sono selezionate 23 righe
- **THEN** l'app mostra "23 da importare" con il totale di entrate e uscite selezionate

#### Scenario: Solo righe da controllare
- **WHEN** l'utente attiva il filtro "Da controllare"
- **THEN** l'app mostra solo le righe senza categoria, i possibili duplicati e le bollette

### Requirement: Isolamento importazioni tra abitazioni
Profili, regole e importazioni MUST riguardare solo l'abitazione della rotta: non membri
ricevono 404, e riferimenti a categorie, modalità o bollette di altre abitazioni MUST
essere rifiutati con 400. Il controllo dei duplicati SHALL considerare solo i movimenti
dell'abitazione.

#### Scenario: Utente non membro
- **WHEN** un utente chiama `POST /api/v1/abitazioni/{abitazioneId}/importazioni/anteprima`
  per un'abitazione di cui non è membro
- **THEN** il sistema risponde 404

#### Scenario: Categoria di un'altra abitazione
- **WHEN** la conferma in "Casa Milano" indica per una riga una categoria di "Casa al mare"
- **THEN** il sistema risponde 400 e non registra nulla

#### Scenario: Bolletta di un'altra abitazione
- **WHEN** la conferma in "Casa Milano" indica il pagamento di una bolletta di "Casa al mare"
- **THEN** il sistema risponde 400 e non registra nulla

#### Scenario: Stesso file in due abitazioni
- **WHEN** lo stesso estratto è già stato importato in "Casa al mare"
- **THEN** in "Casa Milano" le righe non risultano "Già importata"
