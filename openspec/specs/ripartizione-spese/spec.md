# ripartizione-spese Specification

## Purpose

Tiene i conti tra i membri di un'abitazione: chi ha pagato le spese comuni, come si
dividono e chi deve quanto a chi.

## Requirements

### Requirement: Attivazione e quote predefinite
Solo un Amministratore MUST poter attivare o disattivare la ripartizione delle spese di
un'abitazione, indicando la data da cui vale, e impostare il peso di ogni membro (intero
da 0 a 100, almeno uno maggiore di zero). Alla prima attivazione ogni membro SHALL avere
peso 1; un membro che entra in seguito SHALL ricevere peso 1. Tutti i membri MUST poter
consultare le impostazioni.

#### Scenario: Attivazione 50/50
- **WHEN** l'Amministratore attiva la ripartizione dal 01/01/2027 per Mario e Anna
- **THEN** entrambi hanno peso 1 e l'app mostra 50% e 50%

#### Scenario: Quote 60/40
- **WHEN** l'Amministratore imposta peso 3 per Mario e 2 per Anna
- **THEN** le nuove uscite si dividono 60% Mario e 40% Anna

#### Scenario: Modifica da parte di un Membro
- **WHEN** un utente con ruolo Membro prova a cambiare i pesi
- **THEN** il sistema risponde 403

#### Scenario: Tutti i pesi a zero
- **WHEN** l'Amministratore imposta tutti i pesi a 0
- **THEN** il sistema risponde 400

### Requirement: Chi ha pagato un'uscita
Con la ripartizione attiva, ogni uscita con data uguale o successiva a quella di inizio
SHALL avere un pagatore, membro attuale dell'abitazione, oppure nessuno (spesa pagata con
soldi comuni, che non si divide). Se il client non lo indica, il sistema MUST proporre il
titolare della modalità di pagamento, se è un membro attuale; se la modalità non ha titolare,
l'unico intestatario del conto collegato, se è un membro attuale; altrimenti nessuno.

#### Scenario: Carta personale
- **WHEN** Anna registra un'uscita di 60 € con "Carta Anna", di cui è titolare, senza indicare il pagatore
- **THEN** il pagatore è Anna

#### Scenario: Conto cointestato
- **WHEN** Mario registra un'uscita con "Conto comune", senza titolare
- **THEN** l'uscita non ha pagatore e non entra nei saldi tra i membri

#### Scenario: Modalità senza titolare su conto personale
- **WHEN** Mario registra un'uscita con "Bonifico", senza titolare e collegata a "Conto Anna" che ha Anna come unica intestataria, senza indicare il pagatore
- **THEN** il pagatore è Anna

#### Scenario: Modalità senza titolare su conto cointestato
- **WHEN** Mario registra un'uscita con "Bonifico famiglia", senza titolare e collegata a "Conto famiglia" intestato a Mario e Anna
- **THEN** l'uscita non ha pagatore

#### Scenario: Titolare della modalità prevale sul conto
- **WHEN** Anna registra un'uscita con "Bancomat Anna", di cui è titolare, collegata a "Conto famiglia" intestato a Mario e Anna
- **THEN** il pagatore è Anna

#### Scenario: Pagatore indicato a mano
- **WHEN** Mario registra un'uscita con "Carta Anna" indicando sé stesso come pagatore
- **THEN** il pagatore è Mario

#### Scenario: Pagatore non membro
- **WHEN** il client indica come pagatore un utente che non è membro dell'abitazione
- **THEN** il sistema risponde 400

#### Scenario: Uscita precedente alla data di inizio
- **WHEN** la ripartizione vale dal 01/01/2027 e si registra un'uscita datata 20/12/2026
- **THEN** l'uscita non entra nei saldi

#### Scenario: Bolletta pagata
- **WHEN** Anna paga la bolletta del gas con "Carta Anna"
- **THEN** l'uscita creata ha Anna come pagatore ed è divisa secondo le quote

### Requirement: Divisione di un'uscita
Un'uscita con pagatore SHALL essere divisa secondo le quote predefinite, oppure essere
personale del pagatore, oppure divisa con importi indicati per ciascun membro attuale la cui
somma MUST essere uguale all'importo. Le quote MUST essere calcolate al centesimo con somma
pari all'importo e SHALL essere fissate al salvataggio: cambiare i pesi non modifica le
uscite già salvate.

#### Scenario: Divisione in parti
- **WHEN** Mario paga 100 € di spesa con pesi 1/1/1 tra Mario, Anna e Luca
- **THEN** le quote sono 33,34 €, 33,33 € e 33,33 €, per un totale di 100 €

#### Scenario: Spesa personale
- **WHEN** Anna registra un'uscita di 30 € come "Solo mia"
- **THEN** l'uscita non crea debiti verso nessuno

#### Scenario: Divisione personalizzata
- **WHEN** Mario divide una cena di 80 € in 50 € per sé e 30 € per Anna
- **THEN** le quote sono 50 € e 30 €

#### Scenario: Somma personalizzata errata
- **WHEN** le quote personalizzate di un'uscita di 80 € sommano 75 €
- **THEN** il sistema risponde 400

#### Scenario: Pesi cambiati dopo
- **WHEN** un'uscita di gennaio è stata divisa 50/50 e a febbraio i pesi diventano 60/40
- **THEN** l'uscita di gennaio resta divisa 50/50

#### Scenario: Modifica dell'importo
- **WHEN** l'utente cambia l'importo di un'uscita divisa in parti da 100 € a 120 €
- **THEN** le quote vengono ricalcolate sui 120 € con i pesi correnti

### Requirement: Saldi e trasferimenti suggeriti
Il sistema SHALL restituire per ogni membro, attuale o ex con movimenti o regolamenti,
quanto ha pagato per spese ripartite, quanto doveva, i regolamenti dati e ricevuti e il
saldo netto (positivo: deve ricevere). La somma dei saldi MUST essere zero. Il sistema
SHALL proporre i trasferimenti che pareggiano i saldi con al più un trasferimento in meno
del numero di persone coinvolte.

#### Scenario: Due membri
- **WHEN** a gennaio Mario ha pagato uscite divise 50/50 per 600 € e Anna per 360 €
- **THEN** il saldo di Mario è +120 € e quello di Anna −120 €
- **AND** il trasferimento suggerito è "Anna deve 120,00 € a Mario"

#### Scenario: Tre membri
- **WHEN** i saldi sono Mario +90 €, Anna −30 €, Luca −60 €
- **THEN** i trasferimenti suggeriti sono "Luca → Mario 60 €" e "Anna → Mario 30 €"

#### Scenario: Saldi a una data
- **WHEN** l'utente consulta i saldi al 31/01/2027
- **THEN** il sistema considera solo uscite e regolamenti con data fino al 31/01/2027

#### Scenario: Ex membro con saldo aperto
- **WHEN** Luca lascia l'abitazione con saldo −60 €
- **THEN** Luca compare nei saldi come ex membro finché il saldo non è zero

### Requirement: Regolamenti tra membri
Ogni membro MUST poter registrare, modificare ed eliminare un regolamento (da chi, a chi,
importo positivo, data, nota) tra due persone diverse che sono o sono state membri
dell'abitazione. Un regolamento SHALL modificare solo i saldi tra i membri e MUST NOT
comparire tra i movimenti, nei totali, nei saldi delle modalità o nella dashboard.

#### Scenario: Pareggio
- **WHEN** Anna registra un regolamento di 120 € a Mario
- **THEN** i saldi di Mario e Anna tornano a 0
- **AND** i totali delle uscite del mese non cambiano

#### Scenario: Da trasferimento suggerito
- **WHEN** l'utente tocca "Segna come regolato" sul trasferimento "Anna → Mario 120 €"
- **THEN** l'app apre il regolamento già compilato con Anna, Mario, 120 € e la data di oggi

#### Scenario: Stessa persona
- **WHEN** si registra un regolamento da Mario a Mario
- **THEN** il sistema risponde 400

### Requirement: Ripartizione nell'app
Con la ripartizione attiva, il modulo di un'uscita SHALL mostrare "Pagato da" e "Dividi"
(in parti, solo mia, personalizza) e l'app SHALL offrire la pagina "Conti tra membri" con
saldi, trasferimenti suggeriti e regolamenti. Con la ripartizione disattivata questi
elementi MUST NOT essere mostrati.

#### Scenario: Proposta del pagatore nel modulo
- **WHEN** nel nuovo movimento l'utente sceglie la modalità "Carta Anna"
- **THEN** "Pagato da" diventa Anna, salvo che l'utente l'abbia già scelto a mano

#### Scenario: Divisione personalizzata nel modulo
- **WHEN** l'utente sceglie "Personalizza" per un'uscita di 80 € e inserisce 50 € per Mario
- **THEN** il modulo mostra "Da assegnare: 30,00 €" e non permette di salvare finché non è zero

#### Scenario: Ripartizione disattivata
- **WHEN** la ripartizione dell'abitazione è disattivata
- **THEN** il modulo dell'uscita non mostra "Pagato da" e "Dividi"

### Requirement: Isolamento della ripartizione tra abitazioni
Impostazioni, quote, saldi e regolamenti MUST riguardare solo l'abitazione della rotta; un
utente non membro MUST ricevere 404 e i membri indicati come pagatori, nelle quote o nei
regolamenti MUST appartenere all'abitazione, altrimenti 400.

#### Scenario: Utente non membro
- **WHEN** un utente chiama `GET /api/v1/abitazioni/{abitazioneId}/ripartizione/saldi` per
  un'abitazione di cui non è membro
- **THEN** il sistema risponde 404

#### Scenario: Quota per un membro di un'altra abitazione
- **WHEN** una divisione personalizzata in "Casa Milano" assegna una quota a un utente che è
  membro solo di "Casa al mare"
- **THEN** il sistema risponde 400 e non salva nulla

#### Scenario: Saldi separati
- **WHEN** Mario e Anna sono membri di "Casa Milano" e di "Casa al mare"
- **THEN** i saldi di "Casa Milano" non includono le spese di "Casa al mare"
