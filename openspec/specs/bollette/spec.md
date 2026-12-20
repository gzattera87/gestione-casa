# bollette Specification

## Purpose

Registrare le bollette di ciascuna utenza con periodo di competenza, consumo, importo e scadenza, seguirne lo stato fino al pagamento e, al pagamento, generare automaticamente il movimento collegato, così che le spese per le utenze confluiscano nei movimenti dell'abitazione.

## Requirements

### Requirement: Registrazione bolletta
Ogni membro MUST poter registrare una bolletta per un'utenza attiva indicando:
numero documento opzionale, data di emissione, periodo di competenza (dal–al),
consumo opzionale, importo, data di scadenza, note opzionali.

#### Scenario: Bolletta luce
- **WHEN** l'utente registra per "Luce casa" il periodo 01/11/2026–31/12/2026,
  consumo 420 kWh, importo 118,60 €, scadenza 20/01/2027
- **THEN** il sistema la salva con un `Id` numerico generato e stato "Da pagare"
- **AND** calcola il costo unitario 0,2824 €/kWh

#### Scenario: Periodo non valido
- **WHEN** la data di fine periodo è anteriore alla data di inizio
- **THEN** il sistema risponde 400

#### Scenario: Bolletta senza consumo
- **WHEN** l'utente registra una bolletta Internet senza consumo
- **THEN** il sistema la accetta e non calcola il costo unitario

#### Scenario: Conguaglio a credito
- **WHEN** l'utente registra una bolletta con importo negativo (rimborso)
- **THEN** il sistema la accetta e la segnala come "a credito"

### Requirement: Periodi sovrapposti
Il sistema MUST avvisare, senza bloccare il salvataggio, quando il periodo di una nuova bolletta
si sovrappone a quello di un'altra bolletta della stessa utenza.

#### Scenario: Sovrapposizione
- **WHEN** esiste una bolletta 01/11–31/12 e l'utente ne registra una 15/12–15/02
- **THEN** il sistema salva la bolletta e la risposta contiene un avviso di sovrapposizione

### Requirement: Pagamento bolletta
Ogni membro MUST poter segnare una bolletta come pagata indicando data e modalità
di pagamento. Il sistema SHALL creare nella stessa transazione un movimento
collegato: Uscita nella categoria di sistema "Utenze", oppure Entrata nella
categoria di sistema "Rimborsi utenze" se l'importo è negativo, con l'importo del
movimento, il fornitore dell'utenza (se presente) e descrizione
"Bolletta <utenza> <periodo>".

#### Scenario: Pagamento
- **WHEN** l'utente segna come pagata la bolletta da 118,60 € il 18/01/2027 con "Conto corrente"
- **THEN** la bolletta passa a "Pagata" con data pagamento 18/01/2027
- **AND** esiste un movimento di uscita di 118,60 € in data 18/01/2027 su "Conto corrente"
  collegato alla bolletta

#### Scenario: Fornitore dell'utenza
- **WHEN** l'utente paga una bolletta di "Luce casa", che ha fornitore "EnergiaX"
- **THEN** il movimento collegato riporta il fornitore "EnergiaX"
- **AND** se l'utenza non ha fornitore il movimento non ne riporta alcuno

#### Scenario: Modalità proposta
- **WHEN** l'utente apre il pagamento di una bolletta la cui utenza ha una modalità abituale
- **THEN** il modulo propone quella modalità e la data di oggi

#### Scenario: Modalità proposta dalla categoria
- **WHEN** l'utente apre il pagamento di una bolletta la cui utenza non ha una modalità abituale
  e la categoria della bolletta ("Utenze", o "Rimborsi utenze" se a credito) ha come modalità
  abituale "Conto BancaX", attiva
- **THEN** il modulo propone "Conto BancaX"
- **AND** se nemmeno la categoria ha una modalità abituale attiva, propone la predefinita
  dell'abitazione

#### Scenario: Annullamento pagamento
- **WHEN** l'utente annulla il pagamento di una bolletta pagata
- **THEN** il movimento collegato viene eliminato e la bolletta torna "Da pagare"

#### Scenario: Movimento collegato
- **WHEN** l'utente prova a eliminare dalla scheda Movimenti un movimento collegato a una bolletta
- **THEN** il sistema risponde 409 indicando di annullare il pagamento dalla bolletta

### Requirement: Stato e scadenze
Il sistema SHALL esporre per ogni bolletta lo stato: Pagata, Da pagare,
In scadenza (scadenza entro 7 giorni), Scaduta (scadenza passata e non pagata).
L'app SHALL aprire la scheda Bollette con il filtro anno impostato sull'anno corrente.

#### Scenario: Elenco bollette
- **WHEN** l'utente apre la scheda Bollette
- **THEN** vede in cima le bollette scadute e in scadenza, poi le altre per scadenza decrescente
- **AND** può filtrare per utenza e per anno

#### Scenario: Anno corrente preselezionato
- **WHEN** l'utente apre la scheda Bollette l'08/12/2026
- **THEN** il filtro anno vale 2026 e l'elenco contiene solo le bollette il cui periodo di
  competenza tocca il 2026
- **AND** l'utente può scegliere un altro anno oppure "Tutti gli anni"

#### Scenario: Filtro mantenuto nella sessione
- **WHEN** l'utente sceglie "Tutti gli anni", passa alla scheda Movimenti e torna su Bollette
- **THEN** il filtro resta "Tutti gli anni" finché l'app non viene riaperta

### Requirement: Modifica bolletta pagata
Se l'utente modifica importo, conguaglio o quota di conguaglio di una bolletta pagata, il
sistema SHALL aggiornare anche il movimento collegato.

#### Scenario: Correzione importo
- **WHEN** l'utente corregge l'importo di una bolletta pagata da 118,60 € a 116,80 €
- **THEN** anche il movimento collegato vale 116,80 €

#### Scenario: Quota aggiunta dopo il pagamento
- **WHEN** su una bolletta pagata di 300 € l'utente segna il conguaglio con quota 120 €
- **THEN** il movimento collegato vale 180 €

#### Scenario: Conguaglio tolto dopo il pagamento
- **WHEN** l'utente toglie il conguaglio da quella bolletta
- **THEN** il movimento collegato torna a 300 €

### Requirement: Isolamento bollette tra abitazioni
Il sistema MUST rendere le bollette visibili e modificabili solo dai membri dell'abitazione.

#### Scenario: Pagamento di bolletta di un'altra abitazione
- **WHEN** un utente chiama il pagamento, nella rotta di "Casa Milano", sull'Id di una bolletta di "Casa al mare"
- **THEN** il sistema risponde 404 e non crea movimenti

#### Scenario: Pagamento con modalità di un'altra abitazione
- **WHEN** si paga una bolletta di "Casa Milano" indicando una modalità di "Casa al mare"
- **THEN** il sistema risponde 400

### Requirement: Bollette generate da una ricorrenza
Il sistema SHALL indicare per ogni bolletta se è stata generata da una ricorrenza, con il nome
della ricorrenza. Una bolletta generata MUST restare modificabile, pagabile, con pagamento
annullabile ed eliminabile come le altre, senza effetti sulla ricorrenza.

#### Scenario: Indicazione nell'elenco
- **WHEN** l'utente apre la scheda Bollette e c'è la bolletta di "Fibra casa" generata da "Internet"
- **THEN** la bolletta mostra l'icona della ripetizione e, nel dettaglio, "Da ricorrenza: Internet"

#### Scenario: Importo reale diverso
- **WHEN** l'utente corregge l'importo della bolletta generata da 29,90 € a 31,40 € e aggiunge
  il numero documento
- **THEN** la bolletta vale 31,40 € e la ricorrenza "Internet" resta a 29,90 €
- **AND** se la bolletta è pagata, anche il movimento collegato vale 31,40 €

#### Scenario: Annullamento di un pagamento automatico
- **WHEN** l'utente annulla il pagamento di una bolletta registrata già pagata da una ricorrenza
- **THEN** il movimento collegato viene eliminato, la bolletta torna "Da pagare" e la ricorrenza
  non la registra di nuovo

#### Scenario: Bolletta generata di un'altra abitazione
- **WHEN** un utente chiama `GET /api/v1/abitazioni/{abitazioneId}/bollette/{id}` con l'Id di
  una bolletta generata in un'altra abitazione
- **THEN** il sistema risponde 404

### Requirement: Bolletta di conguaglio
Ogni membro MUST poter segnare una bolletta come conguaglio, a debito o a credito, in creazione
e in modifica, anche se pagata. Il flag vale `false` se non indicato. Una bolletta con importo
negativo MUST risultare sempre conguaglio. Il flag MUST NOT cambiare importo o stato della
bolletta; sul movimento di pagamento incide solo attraverso la quota di conguaglio.

#### Scenario: Conguaglio a debito
- **WHEN** l'utente registra per "Gas" una bolletta di 240 € segnata come conguaglio
- **THEN** il sistema la salva con `conguaglio = true` e l'elenco delle bollette mostra "Conguaglio"

#### Scenario: Conguaglio a credito
- **WHEN** l'utente registra una bolletta di -20 € senza indicare il flag
- **THEN** il sistema la salva con `conguaglio = true`

#### Scenario: Bollette esistenti
- **WHEN** viene introdotta la funzione
- **THEN** le bollette con importo negativo sono conguagli e le altre no

#### Scenario: Bolletta di un'altra abitazione
- **WHEN** un utente modifica, nella rotta di "Casa Milano", il flag di una bolletta di "Casa al mare"
- **THEN** il sistema risponde 404 e non salva nulla

### Requirement: Quota di conguaglio
Su una bolletta di conguaglio ogni membro MUST poter indicare la quota dovuta al conguaglio, già
compresa nell'importo. La quota è facoltativa (se assente, per le statistiche vale l'intera
bolletta) e MUST NOT essere zero. Su una bolletta positiva una quota positiva MUST essere minore
dell'importo; una quota negativa è ammessa anche oltre l'importo. Senza conguaglio il sistema
SHALL non conservarla.

#### Scenario: Quota dentro una bolletta ordinaria
- **WHEN** l'utente registra una bolletta di 300 € di conguaglio con quota 120 €
- **THEN** il sistema salva `quotaConguaglio = 120`, l'importo resta 300 € e l'elenco mostra
  "Conguaglio" con 120 €

#### Scenario: Quota a credito
- **WHEN** l'utente registra una bolletta di conguaglio di 80 € con quota -30 €
- **THEN** il sistema la salva

#### Scenario: Quota non indicata
- **WHEN** l'utente segna come conguaglio una bolletta di 240 € senza quota
- **THEN** `quotaConguaglio` è nullo e l'analisi conta 240 € di conguaglio

#### Scenario: Quota zero
- **WHEN** l'utente indica quota 0
- **THEN** il sistema risponde 400 indicando il campo `quotaConguaglio`

#### Scenario: Quota pari o superiore all'importo
- **WHEN** l'utente indica quota 100 € o 120 € su una bolletta di 100 €
- **THEN** il sistema risponde 400 indicando il campo `quotaConguaglio` e non salva nulla

#### Scenario: Conguaglio tolto
- **WHEN** l'utente toglie il conguaglio da una bolletta positiva con una quota
- **THEN** il sistema la salva con `quotaConguaglio` nullo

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

### Requirement: Importo del movimento di pagamento
Il movimento di pagamento di una bolletta positiva con quota di conguaglio positiva e minore
dell'importo SHALL valere importo meno quota. In ogni altro caso SHALL valere l'importo assoluto
della bolletta. La regola vale anche per i pagamenti registrati automaticamente.

#### Scenario: Quota sottratta
- **WHEN** l'utente paga una bolletta del gas di 300 € con quota di conguaglio 120 €
- **THEN** il movimento di uscita vale 180 € e il totale uscite del mese cresce di 180 €
- **AND** la bolletta resta di 300 €

#### Scenario: Conguaglio senza quota
- **WHEN** l'utente paga una bolletta di conguaglio di 240 € senza quota
- **THEN** il movimento vale 240 €

#### Scenario: Quota negativa
- **WHEN** l'utente paga una bolletta di 80 € con quota -30 €
- **THEN** il movimento vale 80 €

#### Scenario: Bolletta a credito
- **WHEN** l'utente paga una bolletta di -20 €
- **THEN** il movimento di entrata vale 20 €

#### Scenario: Ripartizione
- **WHEN** con la ripartizione attiva e due membri a pesi uguali si paga la bolletta di 300 € con
  quota 120 €
- **THEN** ogni membro ha una quota di 90 €

#### Scenario: Bolletta di un'altra abitazione
- **WHEN** un utente chiama il pagamento, nella rotta di "Casa Milano", su una bolletta di
  "Casa al mare" con quota di conguaglio
- **THEN** il sistema risponde 404 e non crea movimenti

#### Scenario: Importo mostrato al pagamento
- **WHEN** l'utente apre il pagamento di quella bolletta di 300 €
- **THEN** il modulo mostra che verrà registrato un movimento di 180 €

### Requirement: Ricalcolo dei movimenti già registrati
All'introduzione della regola il sistema SHALL ricalcolare i movimenti delle bollette già pagate
secondo la stessa regola e adeguare le quote di ripartizione in proporzione a quelle salvate, con
somma pari al nuovo importo. MUST NOT modificare bollette, altri movimenti, data, modalità o
pagatore.

#### Scenario: Bolletta già pagata
- **WHEN** esiste una bolletta pagata di 300 € con quota 120 € e movimento di 300 € diviso
  200 € / 100 €
- **THEN** dopo l'aggiornamento il movimento vale 180 € diviso 120 € / 60 €

#### Scenario: Quota non più valida
- **WHEN** esiste una bolletta pagata di 100 € con quota 120 €
- **THEN** il suo movimento resta di 100 € e alla modifica successiva il sistema chiede di
  correggere la quota

#### Scenario: Isolamento
- **WHEN** l'aggiornamento ricalcola le bollette di "Casa Milano" e "Casa al mare"
- **THEN** ogni movimento e ogni quota restano nella propria abitazione
