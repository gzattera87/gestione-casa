# conti Specification

## Purpose

Descrivere i conti dell'abitazione (conti correnti personali, cointestati o comuni), a cui
si collegano le modalità di pagamento, e calcolarne il saldo corrente a partire dai movimenti
di tutte le modalità collegate.

## Requirements

### Requirement: Gestione conti
Ogni membro MUST poter creare, modificare e consultare i conti dell'abitazione. Ogni conto ha
nome, istituto opzionale, intestatari, saldo iniziale e data del saldo iniziale opzionali,
icona opzionale e ordine. Il nome MUST essere univoco nell'abitazione, senza distinzione
maiuscole/minuscole.

#### Scenario: Creazione conto
- **WHEN** l'utente crea il conto "Conto BancaX" con istituto "BancaX"
- **THEN** il sistema lo salva con un `Id` numerico generato e `Attivo = true`

#### Scenario: Nome duplicato
- **WHEN** si crea un conto con lo stesso nome, a meno di maiuscole, di un conto esistente dell'abitazione
- **THEN** il sistema risponde 409

#### Scenario: Nome mancante
- **WHEN** si crea un conto con nome vuoto
- **THEN** il sistema risponde 400 indicando il campo `nome`

#### Scenario: Saldo iniziale
- **WHEN** l'utente crea "Conto BancaX" con saldo iniziale 1.250,00 € al 01/01/2027
- **THEN** il sistema salva importo e data del saldo iniziale

#### Scenario: Saldo iniziale negativo
- **WHEN** l'utente indica un saldo iniziale di −200,00 € (conto in rosso)
- **THEN** il sistema lo accetta

#### Scenario: Saldo iniziale non valido
- **WHEN** il saldo iniziale ha più di due decimali
- **THEN** il sistema risponde 400 indicando il campo `saldoIniziale`

### Requirement: Intestatari del conto
Un conto SHALL avere zero, uno o più intestatari, scelti tra i membri dell'abitazione, senza
ripetizioni. Senza intestatari è un conto comune della casa, con un intestatario è personale,
con più intestatari è cointestato. Il conto MUST essere visibile a tutti i membri
indipendentemente dagli intestatari.

#### Scenario: Conto personale
- **WHEN** Anna crea "Conto Anna" indicando sé stessa come unica intestataria
- **THEN** il conto è visibile a tutti i membri e mostra Anna come intestataria

#### Scenario: Conto cointestato
- **WHEN** Mario crea "Conto famiglia" con intestatari Mario e Anna
- **THEN** il conto mostra entrambi gli intestatari ed è indicato come cointestato

#### Scenario: Conto comune
- **WHEN** l'utente crea "Cassa comune" senza intestatari
- **THEN** il conto è indicato come comune della casa

#### Scenario: Intestatario non membro
- **WHEN** si indica come intestatario un utente che non è membro dell'abitazione
- **THEN** il sistema risponde 400

#### Scenario: Intestatario ripetuto
- **WHEN** si indica due volte lo stesso membro come intestatario
- **THEN** il sistema risponde 400

#### Scenario: Ex membro intestatario
- **WHEN** Luca, intestatario di "Conto Luca", lascia l'abitazione
- **THEN** il conto resta intestato a Luca e il suo nome continua a comparire
- **AND** modificando il conto senza cambiare gli intestatari il sistema accetta Luca come intestatario già presente

### Requirement: Collegamento delle modalità a un conto
Ogni modalità di pagamento, di qualunque tipo, SHALL poter essere collegata facoltativamente a
un solo conto attivo della stessa abitazione; un conto SHALL poter avere più modalità
collegate. Il dettaglio di un conto MUST elencare le modalità collegate.

#### Scenario: Più modalità sullo stesso conto
- **WHEN** l'utente collega "Bancomat Mario", "Bonifico" e "Carta di credito" a "Conto BancaX"
- **THEN** il dettaglio di "Conto BancaX" elenca le tre modalità

#### Scenario: Collegamento a conto disattivato
- **WHEN** l'utente collega una modalità a un conto disattivato che non era già il suo
- **THEN** il sistema risponde 400

#### Scenario: Conto di un'altra abitazione
- **WHEN** in "Casa Milano" si collega una modalità all'Id di un conto di "Casa al mare"
- **THEN** il sistema risponde 400 e non salva nulla

### Requirement: Saldo corrente per conto
Il sistema SHALL calcolare per ogni conto attivo il saldo corrente come saldo iniziale più
l'effetto dei movimenti di tutte le modalità collegate, con data uguale o successiva alla data
del saldo iniziale: entrate +, uscite −, giroconti in ingresso +, giroconti in uscita −. Il
saldo MUST essere calcolato a ogni richiesta e mai memorizzato.

#### Scenario: Movimenti di più modalità
- **WHEN** "Conto BancaX" ha saldo iniziale 1.000,00 €, un'entrata di 2.000,00 € con "Bonifico",
  un'uscita di 300,00 € con "Bancomat Mario" e un'uscita di 150,00 € con "Carta di credito",
  tutte modalità collegate al conto
- **THEN** il saldo corrente di "Conto BancaX" è 2.550,00 €

#### Scenario: Prelievo verso modalità senza conto
- **WHEN** l'utente registra un giroconto di 100,00 € da "Bancomat Mario" (collegata a "Conto BancaX") a "Contanti" (senza conto)
- **THEN** il saldo di "Conto BancaX" diminuisce di 100,00 €

#### Scenario: Giroconto tra modalità dello stesso conto
- **WHEN** l'utente registra un giroconto da "Bonifico" a "Bancomat Mario", entrambe collegate a "Conto BancaX"
- **THEN** il saldo di "Conto BancaX" non cambia

#### Scenario: Giroconto tra conti
- **WHEN** l'utente registra un giroconto di 500,00 € da "Bonifico" (su "Conto BancaX") a "Bonifico risparmio" (su "Conto deposito")
- **THEN** il saldo di "Conto BancaX" diminuisce di 500,00 € e quello di "Conto deposito" aumenta di 500,00 €

#### Scenario: Movimenti precedenti al saldo iniziale
- **WHEN** una modalità collegata ha un movimento con data anteriore alla data del saldo iniziale del conto
- **THEN** quel movimento non incide sul saldo corrente del conto

#### Scenario: Cambio di conto di una modalità
- **WHEN** l'utente sposta "Carta di credito" da "Conto BancaX" a "Conto Anna"
- **THEN** tutti i movimenti di "Carta di credito", anche quelli già registrati, incidono sul saldo di "Conto Anna" e non più su "Conto BancaX"

#### Scenario: Modalità senza conto
- **WHEN** l'utente registra un'uscita con "Contanti", non collegata ad alcun conto
- **THEN** nessun saldo cambia

### Requirement: Consultazione dei saldi
L'app SHALL mostrare in Impostazioni → Conti ogni conto attivo con intestatari e saldo corrente,
e il totale dei saldi dei conti attivi.

#### Scenario: Elenco conti con saldi
- **WHEN** l'utente apre Impostazioni → Conti
- **THEN** vede ogni conto attivo con intestatari, saldo corrente (in rosso se negativo) e il totale complessivo

#### Scenario: Conto senza movimenti
- **WHEN** un conto non ha modalità collegate né saldo iniziale
- **THEN** il suo saldo corrente è 0,00 €

### Requirement: Ordinamento dei conti
L'utente SHALL poter riordinare i conti; l'elenco dei conti e i saldi MUST rispettare l'ordine scelto, poi il nome. Nei campi che scelgono un conto le voci MUST invece comparire in ordine alfabetico.

#### Scenario: Riordino
- **WHEN** l'utente trascina "Conto Anna" prima di "Conto BancaX"
- **THEN** l'elenco dei conti e dei saldi mostra "Conto Anna" per primo

#### Scenario: Campo Conto in ordine alfabetico
- **WHEN** l'utente ha ordinato a mano "Conto deposito" prima di "Conto Anna" e apre il campo Conto nella modale di una modalità di pagamento
- **THEN** il campo mostra "Conto Anna" prima di "Conto deposito"

#### Scenario: Conti di un'altra abitazione
- **WHEN** un utente non membro dell'abitazione chiede l'elenco dei suoi conti
- **THEN** il sistema risponde 404

### Requirement: Disattivazione invece di cancellazione dei conti
Il sistema MUST disattivare, e non cancellare, un conto con modalità collegate. Un conto
disattivato non SHALL comparire nei saldi né tra i conti proponibili, e le modalità già
collegate MUST restare collegate.

#### Scenario: Eliminazione di conto con modalità collegate
- **WHEN** l'utente elimina "Conto BancaX", a cui è collegata "Bancomat Mario"
- **THEN** il sistema imposta `Attivo = false` e "Bancomat Mario" resta collegata a "Conto BancaX"

#### Scenario: Eliminazione di conto senza modalità
- **WHEN** l'utente elimina un conto senza modalità collegate
- **THEN** il sistema lo cancella insieme ai suoi intestatari

#### Scenario: Riattivazione
- **WHEN** l'utente riattiva "Conto BancaX"
- **THEN** il conto torna nei saldi con il saldo calcolato su tutti i movimenti delle modalità collegate

### Requirement: Conto iniziale
Alla creazione di un'abitazione il sistema SHALL creare il conto comune "Conto corrente", senza
intestatari, e collegarvi la modalità iniziale "Conto corrente".

#### Scenario: Nuova abitazione
- **WHEN** viene creata un'abitazione
- **THEN** esiste il conto "Conto corrente" senza intestatari
- **AND** la modalità "Conto corrente" è collegata a quel conto e "Contanti" non è collegata ad alcun conto

### Requirement: Conversione delle modalità di tipo Conto esistenti
All'introduzione dei conti il sistema MUST creare, per ogni modalità di tipo Conto esistente,
un conto con stesso nome, attivo come la modalità, saldo iniziale e data della modalità e il
titolare della modalità come unico intestatario (nessuno se senza titolare), e collegarvi la
modalità e le carte che vi erano addebitate. Nessun movimento MUST cambiare.

#### Scenario: Conto con carta collegata
- **WHEN** prima della conversione esistono la modalità "Conto BancaX" (tipo Conto, titolare Mario, saldo iniziale 1.000,00 € al 01/01/2027) e "Carta di credito" addebitata su di essa
- **THEN** dopo la conversione esiste il conto "Conto BancaX" intestato a Mario con saldo iniziale 1.000,00 € al 01/01/2027
- **AND** le modalità "Conto BancaX" e "Carta di credito" sono collegate a quel conto

#### Scenario: Saldo invariato
- **WHEN** prima della conversione la modalità "Conto BancaX" aveva saldo corrente 2.600,00 € e nessuna carta collegata
- **THEN** dopo la conversione il conto "Conto BancaX" ha saldo corrente 2.600,00 €

#### Scenario: Altre modalità
- **WHEN** prima della conversione esiste "Satispay" (tipo PortafoglioDigitale) non addebitata su alcun conto
- **THEN** dopo la conversione "Satispay" non è collegata ad alcun conto e il suo saldo iniziale non è più gestito

### Requirement: Isolamento conti tra abitazioni
Il sistema MUST rendere i conti visibili e modificabili solo dai membri dell'abitazione a cui appartengono.

#### Scenario: Conto di un'altra abitazione
- **WHEN** un membro di "Casa Milano" legge o modifica, nella rotta di "Casa Milano", un conto di "Casa al mare"
- **THEN** il sistema risponde 404

#### Scenario: Utente non membro
- **WHEN** un utente che non è membro di "Casa al mare" chiama `GET /api/v1/abitazioni/{abitazioneId}/conti` per quell'abitazione
- **THEN** il sistema risponde 404
