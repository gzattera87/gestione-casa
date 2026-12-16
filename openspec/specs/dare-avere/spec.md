# dare-avere Specification

## Purpose

Tenere traccia, per ogni membro, dei soldi che deve a terzi (debiti) e che terzi gli devono (crediti) e, al saldo, registrare automaticamente il movimento di uscita o di entrata corrispondente nella categoria configurata dall'abitazione.

## Requirements

### Requirement: Registrazione di una voce dare/avere
Ogni membro dell'abitazione MUST poter registrare una voce indicando tipo (Debito = devo io,
Credito = mi devono), controparte (nome a testo libero, obbligatorio, max 80 caratteri),
importo positivo con al massimo due decimali, data e descrizione opzionale (max 200 caratteri).
Una voce nuova è aperta.

#### Scenario: Registrazione di un credito
- **WHEN** Mario registra un credito di 35,00 € verso "Luca" in data 05/02/2027 con descrizione "Cena pizzeria"
- **THEN** il sistema salva la voce con un `Id` numerico generato, Mario come proprietario e stato aperta

#### Scenario: Importo non valido
- **WHEN** l'utente inserisce un importo pari a zero, negativo o con più di due decimali
- **THEN** il sistema risponde 400 indicando il campo `importo`

#### Scenario: Controparte mancante
- **WHEN** l'utente registra una voce con controparte vuota o di soli spazi
- **THEN** il sistema risponde 400 indicando il campo `controparte`

### Requirement: Voci personali del membro
Le voci dare/avere MUST essere visibili e gestibili solo dal membro che le ha registrate. Leggere,
modificare, saldare, annullare o eliminare per Id una voce di un altro membro MUST dare 404.

#### Scenario: Elenco di un altro membro
- **WHEN** Mario ha un credito verso "Luca" e Anna, membro della stessa abitazione, apre la sezione Dare/Avere
- **THEN** Anna non vede la voce di Mario

#### Scenario: Accesso per Id a una voce altrui
- **WHEN** Anna chiama `PUT /api/v1/abitazioni/{abitazioneId}/dare-avere/{id}` con l'Id di una voce di Mario
- **THEN** il sistema risponde 404 e la voce non cambia

### Requirement: Elenco con totali
Il sistema SHALL restituire le voci del membro filtrate per stato (Aperte, Saldate, Tutte; predefinito
Aperte), ordinate per data decrescente, con i totali delle voci aperte: totale debiti, totale crediti
e saldo netto (crediti − debiti), indipendenti dal filtro scelto.

#### Scenario: Totali delle voci aperte
- **WHEN** Mario ha aperti un credito di 35,00 € verso "Luca", un credito di 20,00 € verso "Sara" e un debito di 50,00 € verso "Paolo", e un credito saldato di 100,00 €
- **THEN** l'elenco Aperte mostra le tre voci aperte
- **AND** i totali sono: debiti 50,00 €, crediti 55,00 €, saldo netto 5,00 €

#### Scenario: Filtro voci saldate
- **WHEN** Mario sceglie il filtro Saldate
- **THEN** vede solo le voci saldate, con data e modalità del saldo
- **AND** i totali restano quelli delle voci aperte

#### Scenario: Suggerimento controparti
- **WHEN** Mario scrive "Lu" nel campo controparte di una nuova voce
- **THEN** l'app suggerisce le controparti già usate nelle sue voci che contengono "Lu", come "Luca"

### Requirement: Modifica ed eliminazione di una voce
Il proprietario MUST poter modificare tutti i campi di una voce aperta ed eliminarla. Una voce saldata
MUST NOT essere modificabile (409 con l'indicazione di annullare prima il saldo); eliminarla SHALL
eliminare anche il movimento collegato o, se il movimento salda altre voci, ricalcolarne importo e
descrizione sulle voci rimaste, che restano saldate.

#### Scenario: Correzione importo di una voce aperta
- **WHEN** Mario corregge l'importo del credito verso "Luca" da 35,00 € a 32,50 €
- **THEN** il sistema salva il nuovo importo e aggiorna `ModificatoIl`

#### Scenario: Modifica di una voce saldata
- **WHEN** Mario prova a modificare un credito già saldato
- **THEN** il sistema risponde 409 indicando di annullare prima il saldo

#### Scenario: Eliminazione di una voce saldata
- **WHEN** Mario elimina un debito saldato e conferma
- **THEN** il sistema elimina la voce e il movimento di uscita collegato

#### Scenario: Eliminazione di una voce saldata con altre
- **WHEN** Mario elimina il debito di 20,00 € saldato con altri due in un'uscita di 82,50 € e conferma
- **THEN** il sistema elimina la voce e l'uscita diventa di 62,50 €
- **AND** le altre due voci restano saldate

### Requirement: Saldo di una voce
Il proprietario MUST poter segnare una voce aperta come saldata indicando data e modalità di pagamento
attiva. Il sistema SHALL creare nella stessa transazione un movimento collegato per l'importo intero:
Uscita nella categoria debiti configurata per un Debito, Entrata nella categoria crediti per un
Credito, senza fornitore, con descrizione "Debito verso <controparte>" o "Credito da <controparte>",
seguita da " – <descrizione>" se presente.

#### Scenario: Saldo di un debito
- **WHEN** Mario segna come saldato il debito di 50,00 € verso "Paolo" il 10/02/2027 con "Satispay" e la categoria debiti configurata è "Prestiti"
- **THEN** la voce risulta saldata con data 10/02/2027 e modalità "Satispay"
- **AND** esiste un'uscita di 50,00 € del 10/02/2027 in "Prestiti" su "Satispay" con descrizione "Debito verso Paolo", registrata da Mario e collegata alla voce

#### Scenario: Saldo di un credito
- **WHEN** Mario segna come saldato il credito di 35,00 € verso "Luca", descrizione "Cena pizzeria", con "Contanti" e la categoria crediti configurata è "Rimborsi ricevuti"
- **THEN** esiste un'entrata di 35,00 € in "Rimborsi ricevuti" su "Contanti" con descrizione "Credito da Luca – Cena pizzeria"

#### Scenario: Voce già saldata
- **WHEN** l'utente prova a saldare una voce già saldata
- **THEN** il sistema risponde 409 e non crea movimenti

#### Scenario: Modalità disattivata
- **WHEN** l'utente salda una voce con una modalità disattivata
- **THEN** il sistema risponde 400 indicando il campo `modalitaPagamentoId` e la voce resta aperta

#### Scenario: Credito incassato su modalità di altri
- **WHEN** Anna salda un suo credito con "Bonifico Mario", collegata a "Conto Mario" intestato solo a Mario
- **THEN** il sistema risponde 400, come per ogni entrata registrata su una modalità di altri

#### Scenario: Modalità proposta
- **WHEN** l'utente apre il saldo di un credito e la categoria crediti configurata ha una modalità abituale attiva
- **THEN** il modulo propone quella modalità e la data di oggi
- **AND** altrimenti propone la modalità predefinita dell'abitazione

### Requirement: Categoria non configurata
Se la categoria per il tipo della voce non è configurata, o è disattivata, il sistema MUST rifiutare il
saldo con 409 e un messaggio che invita a configurare la categoria nelle impostazioni dare/avere,
senza creare movimenti.

#### Scenario: Categoria crediti non configurata
- **WHEN** Mario salda un credito e l'abitazione non ha una categoria crediti configurata
- **THEN** il sistema risponde 409 e la voce resta aperta

#### Scenario: Categoria debiti disattivata
- **WHEN** Mario salda un debito e la categoria debiti configurata "Prestiti" è stata disattivata
- **THEN** il sistema risponde 409 e la voce resta aperta

### Requirement: Ripartizione del debito saldato
Il movimento di uscita generato dal saldo di uno o più debiti MUST essere a carico del solo
proprietario delle voci: se la ripartizione delle spese è attiva e la data del saldo non precede la
data da cui vale, il movimento SHALL avere come pagatore il proprietario e divisione Personale, anche
quando il suo importo viene ricalcolato.

#### Scenario: Debito saldato con ripartizione attiva
- **WHEN** la ripartizione è attiva dal 01/01/2027 e Mario salda un debito di 50,00 € il 10/02/2027 con "Conto corrente" comune
- **THEN** l'uscita generata ha pagatore Mario e divisione Personale
- **AND** non genera debiti di Anna verso Mario

#### Scenario: Importo ricalcolato con ripartizione attiva
- **WHEN** la ripartizione è attiva e Mario annulla il saldo di una sola voce da 20,00 € di un'uscita raggruppata di 82,50 €
- **THEN** l'uscita di 62,50 € resta interamente a carico di Mario
- **AND** non genera debiti tra i membri

### Requirement: Annullamento del saldo
Il proprietario MUST poter annullare il saldo di una voce saldata: il sistema SHALL eliminare il
movimento collegato e la voce torna aperta. Se il movimento salda più voci, l'app MUST chiedere se
annullare tutto il gruppo, eliminando il movimento e riaprendo tutte le voci, o solo quella voce,
ricalcolando importo e descrizione del movimento sulle voci rimaste.

#### Scenario: Annullamento
- **WHEN** Mario annulla il saldo del debito verso "Paolo"
- **THEN** l'uscita collegata viene eliminata e la voce torna tra le aperte

#### Scenario: Annullamento di una voce aperta
- **WHEN** l'utente annulla il saldo di una voce aperta
- **THEN** il sistema risponde 409

#### Scenario: Scelta per una voce saldata con altre
- **WHEN** Mario chiede di annullare il saldo di una voce pagata insieme ad altre due
- **THEN** l'app propone "Tutto il gruppo", "Solo questa voce" e la rinuncia, senza cambiare nulla prima della scelta

#### Scenario: Annullamento di tutto il gruppo
- **WHEN** Mario sceglie "Tutto il gruppo"
- **THEN** il movimento viene eliminato e le tre voci tornano aperte

#### Scenario: Annullamento di una sola voce del gruppo
- **WHEN** Mario sceglie "Solo questa voce" per il debito di 20,00 € di un'uscita raggruppata di 82,50 €
- **THEN** la voce torna aperta e l'uscita diventa di 62,50 €, con la stessa data e modalità
- **AND** la descrizione dell'uscita non contiene più quella della voce riaperta
- **AND** le altre due voci restano saldate

#### Scenario: Annullamento dell'ultima voce rimasta
- **WHEN** le altre voci del gruppo sono già state riaperte e Mario annulla il saldo dell'ultima
- **THEN** il movimento viene eliminato e la voce torna aperta

### Requirement: Movimento collegato a una voce
Un movimento generato dal saldo di una voce MUST NOT essere modificato né eliminato dalla scheda
Movimenti: il sistema risponde 409 indicando di annullare il saldo dalla sezione Dare/Avere.
Il movimento SHALL indicare di essere collegato a una voce dare/avere.

#### Scenario: Eliminazione dalla scheda Movimenti
- **WHEN** l'utente prova a eliminare dalla scheda Movimenti l'uscita generata dal saldo del debito verso "Paolo"
- **THEN** il sistema risponde 409 indicando di annullare il saldo dalla sezione Dare/Avere

#### Scenario: Visibilità del movimento agli altri membri
- **WHEN** Mario salda un debito e Anna apre i movimenti del mese
- **THEN** Anna vede l'uscita "Debito verso Paolo" come ogni altra uscita, ma non la voce dare/avere

### Requirement: Impostazioni categorie dare/avere
Ogni abitazione SHALL avere una categoria per i debiti saldati (di tipo Uscita) e una per i crediti
incassati (di tipo Entrata), entrambe opzionali. Ogni membro MUST poterle leggere; solo gli
Amministratori MUST poterle modificare, scegliendo tra le categorie attive del tipo corretto.

#### Scenario: Configurazione
- **WHEN** un Amministratore imposta "Prestiti" come categoria debiti e "Rimborsi ricevuti" come categoria crediti
- **THEN** i saldi successivi usano queste categorie

#### Scenario: Categoria di tipo sbagliato
- **WHEN** un Amministratore imposta come categoria debiti una categoria di tipo Entrata
- **THEN** il sistema risponde 400 indicando il campo `categoriaDebitiId`

#### Scenario: Modifica da un Membro
- **WHEN** un utente con ruolo Membro prova a modificare le impostazioni dare/avere
- **THEN** il sistema risponde 403

#### Scenario: Movimenti già generati
- **WHEN** un Amministratore cambia la categoria debiti da "Prestiti" a "Varie"
- **THEN** i movimenti già generati restano in "Prestiti"

### Requirement: Isolamento dare/avere tra abitazioni
Il sistema MUST rendere voci e impostazioni dare/avere accessibili solo ai membri dell'abitazione e
MUST rifiutare riferimenti a categorie o modalità di altre abitazioni.

#### Scenario: Utente non membro
- **WHEN** un utente non membro di "Casa Milano" chiama `GET /api/v1/abitazioni/{abitazioneId}/dare-avere` di "Casa Milano"
- **THEN** il sistema risponde 404

#### Scenario: Voce di un'altra abitazione
- **WHEN** Mario chiama il saldo, nella rotta di "Casa Milano", sull'Id di una sua voce di "Casa al mare"
- **THEN** il sistema risponde 404 e non crea movimenti

#### Scenario: Saldo con modalità di un'altra abitazione
- **WHEN** Mario salda una voce di "Casa Milano" indicando una modalità di "Casa al mare"
- **THEN** il sistema risponde 400 indicando il campo `modalitaPagamentoId`

#### Scenario: Categoria di un'altra abitazione nelle impostazioni
- **WHEN** un Amministratore di "Casa Milano" imposta come categoria crediti una categoria di "Casa al mare"
- **THEN** il sistema risponde 400 indicando il campo `categoriaCreditiId`

### Requirement: Saldo raggruppato di più voci
Il proprietario MUST poter saldare insieme da 1 a 100 voci aperte indicando una sola data e una sola
modalità di pagamento attiva. Il sistema SHALL creare nella stessa transazione un unico movimento pari
alla somma delle voci e collegarlo a tutte, con le stesse regole di categoria, modalità e blocco dalla
scheda Movimenti del saldo di una voce. Se una voce non è saldabile, nessuna MUST essere saldata.

#### Scenario: Più debiti pagati insieme
- **WHEN** Mario salda insieme i debiti verso "Paolo" di 50,00 €, 20,00 € e 12,50 € il 10/02/2027 con "Satispay" e la categoria debiti è "Prestiti"
- **THEN** esiste una sola uscita di 82,50 € del 10/02/2027 in "Prestiti" su "Satispay"
- **AND** le tre voci risultano saldate con data 10/02/2027 e modalità "Satispay"

#### Scenario: Più crediti incassati insieme
- **WHEN** Mario salda insieme due crediti da "Luca" di 35,00 € e 15,00 € e la categoria crediti è "Rimborsi ricevuti"
- **THEN** esiste una sola entrata di 50,00 € in "Rimborsi ricevuti"

#### Scenario: Una voce già saldata nel gruppo
- **WHEN** l'utente salda insieme due voci e una delle due è già saldata
- **THEN** il sistema risponde 409, non crea movimenti e l'altra voce resta aperta

#### Scenario: Stessa voce saldata da due richieste contemporanee
- **WHEN** due richieste contemporanee saldano gruppi che contengono la stessa voce
- **THEN** una sola va a buon fine e l'altra riceve 409 senza creare movimenti

#### Scenario: Modalità non valida
- **WHEN** l'utente salda un gruppo con una modalità disattivata o di un'altra abitazione
- **THEN** il sistema risponde 400 indicando il campo `modalitaPagamentoId` e tutte le voci restano aperte

#### Scenario: Categoria non configurata
- **WHEN** l'utente salda un gruppo di crediti e la categoria crediti non è configurata o è disattivata
- **THEN** il sistema risponde 409 e tutte le voci restano aperte

#### Scenario: Elenco di voci non valido
- **WHEN** la richiesta non contiene voci, ne contiene più di 100 o ripete la stessa voce
- **THEN** il sistema risponde 400 indicando il campo `vociIds`

#### Scenario: Somma oltre il massimo
- **WHEN** la somma delle voci supera l'importo massimo di un movimento (9.999.999.999,99 €)
- **THEN** il sistema risponde 400 indicando il campo `vociIds` e tutte le voci restano aperte

### Requirement: Omogeneità delle voci raggruppate
Le voci saldate insieme MUST avere lo stesso tipo e la stessa controparte, confrontata senza
distinguere maiuscole e minuscole. Altrimenti il sistema MUST rispondere 400 indicando il campo
`vociIds`, senza creare movimenti.

#### Scenario: Debiti e crediti insieme
- **WHEN** Mario prova a saldare insieme un debito verso "Paolo" e un credito da "Paolo"
- **THEN** il sistema risponde 400 indicando il campo `vociIds` e le due voci restano aperte

#### Scenario: Controparti diverse
- **WHEN** Mario prova a saldare insieme un debito verso "Paolo" e uno verso "Sara"
- **THEN** il sistema risponde 400 indicando il campo `vociIds` e le due voci restano aperte

#### Scenario: Stessa controparte scritta diversamente
- **WHEN** Mario salda insieme un debito verso "Paolo" e uno verso "paolo"
- **THEN** il saldo riesce con un solo movimento

### Requirement: Descrizione del movimento raggruppato
Il movimento di un saldo raggruppato SHALL avere descrizione "Debito verso <controparte>" o "Credito
da <controparte>", seguita da " – " e dalle descrizioni presenti nelle voci, separate da virgola e in
ordine di data, entro 200 caratteri. La controparte è quella della voce più vecchia.

#### Scenario: Voci con descrizione
- **WHEN** Mario salda insieme tre debiti verso "Paolo": "Cena" del 01/02/2027, uno senza descrizione del 02/02/2027 e "Regalo" del 03/02/2027
- **THEN** il movimento ha descrizione "Debito verso Paolo – Cena, Regalo"

#### Scenario: Voci senza descrizione
- **WHEN** nessuna delle voci raggruppate ha una descrizione
- **THEN** il movimento ha descrizione "Debito verso Paolo"

### Requirement: Isolamento del saldo raggruppato
Il saldo raggruppato MUST operare solo su voci del membro che lo chiede, nell'abitazione della rotta.

#### Scenario: Voce di un altro membro
- **WHEN** Anna include in un saldo raggruppato una voce di Mario
- **THEN** il sistema risponde 404 e nessuna voce viene saldata

#### Scenario: Voce di un'altra abitazione
- **WHEN** Mario include, nella rotta di "Casa Milano", una sua voce di "Casa al mare"
- **THEN** il sistema risponde 404 e nessuna voce viene saldata

#### Scenario: Utente non membro
- **WHEN** un utente non membro di "Casa Milano" chiede un saldo raggruppato in "Casa Milano"
- **THEN** il sistema risponde 404

### Requirement: Selezione multipla nell'elenco
Nell'elenco delle voci aperte l'app SHALL offrire una modalità di selezione che mostra il numero e il
totale delle voci scelte e permette di saldarle insieme. Dopo la prima scelta MUST rendere non
selezionabili le voci di tipo o controparte diversi.

#### Scenario: Selezione di più voci
- **WHEN** Mario attiva la selezione e sceglie due debiti verso "Paolo" di 50,00 € e 20,00 €
- **THEN** l'app mostra "2 voci" e 70,00 € e permette di saldarle
- **AND** i crediti e i debiti verso altre controparti non sono selezionabili

#### Scenario: Conferma del saldo raggruppato
- **WHEN** Mario salda le voci selezionate
- **THEN** il modulo riepiloga le voci e il totale e chiede una sola data e una sola modalità
- **AND** dopo la conferma la selezione si chiude e l'elenco si aggiorna

#### Scenario: Rinuncia nel modulo
- **WHEN** Mario chiude il modulo di saldo senza confermare
- **THEN** la selezione resta com'era

#### Scenario: Uscita dalla selezione
- **WHEN** Mario annulla la selezione, cambia filtro o cambia abitazione
- **THEN** la selezione si svuota e nessuna voce cambia

### Requirement: Indicazione del saldo raggruppato
Per ogni voce saldata il sistema SHALL indicare quante voci sono state saldate con lo stesso movimento
e l'importo totale del movimento; l'app SHALL mostrarli quando le voci sono più di una.

#### Scenario: Voce saldata con altre
- **WHEN** Mario apre le voci saldate e il debito di 50,00 € verso "Paolo" è stato pagato con altri due per 82,50 € totali
- **THEN** la voce mostra il proprio importo di 50,00 € e che fa parte di un pagamento di 3 voci per 82,50 €

#### Scenario: Voce saldata da sola
- **WHEN** Mario apre le voci saldate e una voce è stata saldata da sola
- **THEN** la voce non mostra indicazioni di raggruppamento
