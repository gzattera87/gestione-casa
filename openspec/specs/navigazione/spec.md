# navigazione Specification

## Purpose

Definisce la navigazione principale dell'app: le voci sempre visibili nella barra in basso
e il menu "La mia area" che raccoglie le sezioni usate più di rado, così che la barra resti
leggibile e comoda da toccare su un telefono.

## Requirements

### Requirement: Voci della barra in basso
La barra in basso MUST mostrare esattamente quattro voci, in quest'ordine: "Movimenti",
"Spesa", "Dare/Avere" e "La mia area". Ogni voce MUST avere icona ed etichetta leggibili
senza essere troncate su uno schermo largo 360 px.

#### Scenario: Barra su un telefono
- **WHEN** l'utente apre l'app su un telefono largo 360 px
- **THEN** la barra mostra "Movimenti", "Spesa", "Dare/Avere" e "La mia area", ciascuna con icona ed etichetta intera
- **AND** la barra non mostra "Bollette", "Dashboard" né "Impostazioni"

#### Scenario: Apertura di una sezione principale
- **WHEN** l'utente tocca "Spesa" nella barra
- **THEN** l'app mostra l'elenco delle liste della spesa

### Requirement: Menu La mia area
Toccando "La mia area" l'app MUST aprire, senza cambiare pagina, un menu a ventaglio che
si espande sopra la voce con tre scelte etichettate, in quest'ordine dall'alto: "Impostazioni",
"Dashboard", "Bollette". Scegliendo una voce l'app MUST aprire la sezione corrispondente e
chiudere il menu.

#### Scenario: Apertura del menu
- **WHEN** l'utente è su Movimenti e tocca "La mia area"
- **THEN** sopra la voce compaiono "Bollette", "Dashboard" e "Impostazioni", ognuna con icona ed etichetta
- **AND** la pagina Movimenti resta quella aperta, coperta da uno sfondo scurito

#### Scenario: Scelta di una voce
- **WHEN** il menu è aperto e l'utente tocca "Bollette"
- **THEN** l'app mostra la sezione Bollette e il menu si chiude

#### Scenario: Voce della sezione già aperta
- **WHEN** l'utente è su Dashboard, apre il menu e tocca "Dashboard"
- **THEN** il menu si chiude e l'app resta sulla Dashboard

### Requirement: Chiusura del menu senza scelta
Il menu "La mia area" MUST chiudersi senza cambiare pagina quando l'utente tocca di nuovo
"La mia area", tocca lo sfondo scurito o preme il tasto Indietro del dispositivo. Mentre il
menu è aperto, la pagina sottostante MUST NOT ricevere i tocchi.

#### Scenario: Tocco sullo sfondo
- **WHEN** il menu è aperto sopra Movimenti e l'utente tocca lo sfondo scurito nel punto del pulsante "+"
- **THEN** il menu si chiude, l'app resta su Movimenti e non si apre l'inserimento di un movimento

#### Scenario: Tasto Indietro
- **WHEN** il menu è aperto su un dispositivo Android e l'utente preme Indietro
- **THEN** il menu si chiude e l'app resta sulla pagina aperta

#### Scenario: Secondo tocco su La mia area
- **WHEN** il menu è aperto e l'utente tocca di nuovo "La mia area"
- **THEN** il menu si chiude

#### Scenario: Cambio di pagina
- **WHEN** il menu è aperto e l'app cambia pagina per un altro motivo (es. tocco su una notifica di promemoria)
- **THEN** il menu si chiude

### Requirement: Voce attiva evidenziata
La barra MUST evidenziare la voce della sezione aperta. Quando la pagina aperta è Bollette,
Dashboard, Impostazioni o una loro sottopagina, MUST risultare evidenziata "La mia area" e
nessun'altra voce.

#### Scenario: Sottopagina delle impostazioni
- **WHEN** l'utente apre Impostazioni → Categorie
- **THEN** nella barra è evidenziata "La mia area"

#### Scenario: Apertura da notifica
- **WHEN** l'utente tocca il promemoria di una bolletta in scadenza
- **THEN** l'app mostra la sezione Bollette e nella barra è evidenziata "La mia area"

#### Scenario: Sezione principale
- **WHEN** l'utente è su una lista della spesa aperta
- **THEN** nella barra è evidenziata "Spesa"

### Requirement: Indirizzi delle sezioni invariati
Le sezioni spostate nel menu MUST restare raggiungibili agli stessi indirizzi di prima, così
che link salvati, notifiche e collegamenti interni continuino ad aprirle.

#### Scenario: Link diretto alle bollette
- **WHEN** l'utente apre l'indirizzo `/tabs/bollette` da un segnalibro
- **THEN** l'app mostra la sezione Bollette

#### Scenario: Nessuna abitazione
- **WHEN** l'utente accede e non fa parte di alcuna abitazione
- **THEN** l'app apre Impostazioni → Abitazioni come prima e nella barra è evidenziata "La mia area"

### Requirement: Nessuna ricarica trascinando
Trascinare una pagina verso il basso MUST NOT ricaricare l'app, qualunque sia la pagina aperta. Il trascinamento aggiorna solo i dati delle pagine che offrono un aggiornamento proprio.

#### Scenario: Pagina senza aggiornamento proprio
- **WHEN** l'utente, dall'inizio della pagina Bollette, trascina verso il basso
- **THEN** l'app non si ricarica e la pagina resta com'è

#### Scenario: Pagina con aggiornamento proprio
- **WHEN** l'utente trascina verso il basso la pagina Movimenti
- **THEN** si aggiornano i dati e l'app non si ricarica
