# visibilita-entrate Specification

## Purpose

Stabilisce di chi è ogni entrata dell'abitazione (del membro, condivisa o di altri) e garantisce
che nessun membro possa leggere, modificare o registrare le entrate personali degli altri membri.

## Requirements

### Requirement: Proprietà di un'entrata
Il sistema SHALL classificare ogni entrata, per il membro che la consulta, come sua, condivisa o
di altri, in base al conto collegato alla modalità dell'entrata. Con conto: sua se il membro è
l'unico intestatario, condivisa se il conto non ha intestatari o il membro è uno dei più
intestatari, di altri altrimenti. Senza conto decide il titolare della modalità: nessun
titolare = condivisa. Uscite e giroconti MUST restare visibili a tutti i membri.

#### Scenario: Entrata su conto personale
- **WHEN** l'entrata "Stipendio" di 2.100 € è registrata con "Bonifico Mario", collegata a "Conto Mario" intestato solo a Mario
- **THEN** per Mario è sua e per Anna è di altri

#### Scenario: Entrata su conto comune
- **WHEN** un'entrata è registrata con "Conto corrente", collegata al conto comune "Conto corrente" senza intestatari
- **THEN** è condivisa per ogni membro

#### Scenario: Entrata su conto cointestato
- **WHEN** un'entrata è registrata su "Conto famiglia", cointestato a Mario e Anna, e Luca è membro dell'abitazione
- **THEN** è condivisa per Mario e Anna ed è di altri per Luca

#### Scenario: Modalità senza conto con titolare
- **WHEN** un'entrata è registrata con "Contanti Anna", senza conto e con titolare Anna
- **THEN** per Anna è sua e per Mario è di altri

#### Scenario: Modalità senza conto né titolare
- **WHEN** un'entrata è registrata con "Contanti", senza conto e senza titolare
- **THEN** è condivisa per ogni membro

#### Scenario: Uscita su conto personale
- **WHEN** Mario registra un'uscita con "Bancomat Mario", collegata a "Conto Mario"
- **THEN** Anna vede l'uscita come prima

### Requirement: Rimborsi di bollette sempre condivisi
Un'entrata che è il pagamento di una bolletta (conguaglio a credito) SHALL essere condivisa per
ogni membro, qualunque sia la modalità con cui è registrata.

#### Scenario: Rimborso su conto personale
- **WHEN** il rimborso di 20 € della bolletta "Luce casa" è incassato con "Bonifico Mario", collegata a "Conto Mario"
- **THEN** anche Anna vede l'entrata di 20 € in "Rimborsi utenze"

### Requirement: Proprietà calcolata al momento
La proprietà di un'entrata MUST essere calcolata a ogni richiesta dallo stato attuale di
modalità, conto e intestatari, e mai memorizzata: un cambio di conto o di intestatari SHALL
valere anche per le entrate già registrate.

#### Scenario: Nuovo cointestatario
- **WHEN** Anna viene aggiunta come intestataria di "Conto Mario"
- **THEN** le entrate già registrate su "Conto Mario" diventano condivise per Mario e Anna

#### Scenario: Modalità spostata su un conto personale
- **WHEN** "Bonifico" viene spostata dal conto comune a "Conto Mario"
- **THEN** tutte le entrate con "Bonifico", anche quelle già registrate, diventano di altri per Anna

### Requirement: Entrate di altri non accessibili
Il sistema MUST NOT restituire a un membro le entrate di altri, né i loro importi in alcun
totale, statistica o dettaglio. Leggere, modificare o eliminare per Id un'entrata di altri MUST
dare 404, come per un movimento inesistente.

#### Scenario: Dettaglio di un'entrata di altri
- **WHEN** Anna chiama `GET /api/v1/abitazioni/{abitazioneId}/movimenti/{id}` con l'Id dello "Stipendio" di Mario
- **THEN** il sistema risponde 404

#### Scenario: Modifica di un'entrata di altri
- **WHEN** Anna chiama `PUT /api/v1/abitazioni/{abitazioneId}/movimenti/{id}` con l'Id dello "Stipendio" di Mario
- **THEN** il sistema risponde 404 e il movimento non cambia

#### Scenario: Eliminazione di un'entrata di altri
- **WHEN** Anna chiama `DELETE /api/v1/abitazioni/{abitazioneId}/movimenti/{id}` con l'Id dello "Stipendio" di Mario
- **THEN** il sistema risponde 404 e il movimento resta

### Requirement: Entrate solo su modalità proprie o condivise
Un membro MUST poter registrare o salvare un'entrata solo con una modalità su cui l'entrata
sarebbe sua o condivisa; altrimenti il sistema MUST rispondere 400 indicando il campo
`modalitaPagamentoId`. La regola SHALL valere per creazione, modifica e righe importate. Non
SHALL valere per i rimborsi delle bollette.

#### Scenario: Entrata sul conto di un altro
- **WHEN** Anna registra un'entrata di 100 € con "Bonifico Mario", collegata a "Conto Mario" intestato solo a Mario
- **THEN** il sistema risponde 400 indicando il campo `modalitaPagamentoId` e non salva nulla

#### Scenario: Uscita trasformata in entrata di altri
- **WHEN** Anna modifica un'uscita registrata con "Bancomat Mario" cambiandone il tipo in Entrata
- **THEN** il sistema risponde 400 indicando il campo `modalitaPagamentoId`

#### Scenario: Riga importata
- **WHEN** Anna importa un file con un'entrata sulla modalità "Bonifico Mario"
- **THEN** quella riga è segnalata come non valida e non viene importata

#### Scenario: Entrata sul proprio conto
- **WHEN** Mario registra un'entrata con "Bonifico Mario"
- **THEN** il sistema la salva

### Requirement: Isolamento entrate tra abitazioni
La proprietà delle entrate MUST valutarsi solo sui dati dell'abitazione nella rotta: un utente
non membro riceve 404, e una modalità di un'altra abitazione resta rifiutata con 400.

#### Scenario: Utente non membro
- **WHEN** un utente che non è membro di "Casa al mare" chiama `GET /api/v1/abitazioni/{abitazioneId}/dashboard/entrate` per quell'abitazione
- **THEN** il sistema risponde 404

#### Scenario: Modalità di un'altra abitazione
- **WHEN** Mario registra in "Casa Milano" un'entrata con l'Id di una sua modalità personale di "Casa al mare"
- **THEN** il sistema risponde 400 e non salva nulla
