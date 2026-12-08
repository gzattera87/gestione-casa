# dashboard Specification

## Purpose

Mostra quanto costa la casa nel tempo: aggrega movimenti e bollette di un'abitazione
in statistiche per mese, categoria, utenza e membro, con il confronto con l'anno precedente.

## Requirements

### Requirement: Anno di riferimento
Le statistiche annuali MUST riferirsi a un anno solare indicato dal client; senza
indicazione il sistema SHALL usare l'anno corrente. Un anno fuori dall'intervallo
2000–2100 MUST essere rifiutato con 400. Ogni serie mensile SHALL contenere sempre
i 12 mesi dell'anno, con 0 nei mesi senza dati.

#### Scenario: Anno predefinito
- **WHEN** l'utente chiede la spesa mensile senza indicare l'anno, il 08/12/2026
- **THEN** il sistema restituisce i dati del 2026 con 12 mesi, da gennaio a dicembre

#### Scenario: Anno non valido
- **WHEN** il client chiede le statistiche per l'anno 1850
- **THEN** il sistema risponde 400 con un ProblemDetails

#### Scenario: Mese senza movimenti
- **WHEN** in marzo 2027 non ci sono uscite
- **THEN** la serie del 2027 contiene marzo con totale 0

### Requirement: Spesa mensile per categoria
Il sistema SHALL restituire, per ogni mese dell'anno, il totale delle uscite e il
dettaglio per categoria, secondo la data del movimento (criterio di cassa). Entrate
e giroconti MUST essere esclusi. Le categorie disattivate SHALL comparire se hanno
uscite nell'anno.

#### Scenario: Uscite di gennaio
- **WHEN** a gennaio 2027 ci sono uscite per 300 € in "Spesa alimentare" e 118,60 € in "Utenze",
  un'entrata di 2.000 € e un giroconto di 500 €
- **THEN** gennaio vale 418,60 € con le due categorie e i rispettivi importi
- **AND** l'entrata e il giroconto non sono conteggiati

#### Scenario: Categoria disattivata
- **WHEN** la categoria "Palestra", disattivata a giugno, ha uscite a febbraio
- **THEN** compare nel dettaglio di febbraio con il suo nome

#### Scenario: Bolletta pagata
- **WHEN** una bolletta di competenza novembre–dicembre 2026 viene pagata il 18/01/2027
- **THEN** il suo importo rientra nella spesa di gennaio 2027 nella categoria "Utenze"

### Requirement: Confronto con l'anno precedente
Per la spesa mensile e per il costo utenze il sistema SHALL restituire anche il
totale di ogni mese dell'anno precedente e il totale dei due anni. L'app SHALL
mostrare la variazione percentuale annua, e nessuna percentuale se l'anno
precedente vale 0.

#### Scenario: Confronto mensile
- **WHEN** l'utente consulta il 2027 e a gennaio 2026 le uscite erano 380 €
- **THEN** gennaio 2027 riporta 418,60 € e, per l'anno precedente, 380 €

#### Scenario: Variazione annua
- **WHEN** le uscite del 2027 sono 12.600 € e quelle del 2026 erano 12.000 €
- **THEN** l'app mostra +5,0% rispetto al 2026

#### Scenario: Anno precedente vuoto
- **WHEN** l'abitazione non ha uscite nel 2026
- **THEN** l'app mostra i totali del 2027 senza variazione percentuale

### Requirement: Costo utenze ripartito per mese
Il sistema SHALL attribuire l'importo di ogni bolletta, pagata o no, ai mesi del suo
periodo di competenza in proporzione ai giorni, e restituire per ogni mese
dell'anno il totale e il dettaglio per utenza. I conguagli a credito MUST ridurre
il costo dei mesi interessati.

#### Scenario: Bolletta bimestrale
- **WHEN** la bolletta di "Luce casa" del periodo 01/11/2026–31/12/2026 vale 118,60 €
- **THEN** novembre 2026 riceve 58,33 € e dicembre 2026 riceve 60,27 € per "Luce casa"

#### Scenario: Bolletta a cavallo d'anno
- **WHEN** l'utente consulta il 2027 e una bolletta del gas copre 15/12/2026–15/02/2027
- **THEN** nel 2027 compaiono solo le quote di gennaio e febbraio
- **AND** la quota di dicembre compare nel 2026 come anno precedente

#### Scenario: Bolletta non pagata
- **WHEN** una bolletta di competenza marzo 2027 non è ancora pagata
- **THEN** il suo importo rientra comunque nel costo di marzo 2027

#### Scenario: Conguaglio a credito
- **WHEN** una bolletta di "Luce casa" di -20 € copre aprile 2027
- **THEN** il costo di "Luce casa" in aprile 2027 diminuisce di 20 €

### Requirement: Costo unitario nel tempo
Il sistema SHALL restituire, per ogni utenza con unità di misura, il costo unitario
(importo / consumo, in €/kWh, €/Smc, €/m³...) di ogni bolletta con consumo e
importo positivi il cui periodo termina nell'intervallo richiesto, ordinato per
periodo. Senza intervallo SHALL usare gli ultimi 24 mesi; un intervallo invertito
MUST dare 400.

#### Scenario: Andamento luce e gas
- **WHEN** "Luce casa" ha tre bollette con consumo e "Gas" due, negli ultimi 24 mesi
- **THEN** il sistema restituisce due serie, una in €/kWh con tre punti e una in €/Smc con due
- **AND** ogni punto riporta periodo, consumo, importo e costo unitario a 4 decimali

#### Scenario: Bollette escluse
- **WHEN** una bolletta Internet non ha consumo e una bolletta del gas è un conguaglio a credito
- **THEN** nessuna delle due produce un punto

#### Scenario: Intervallo invertito
- **WHEN** il client chiede l'intervallo da 2027-06 a 2027-01
- **THEN** il sistema risponde 400

### Requirement: Spesa per membro
Il sistema SHALL restituire, per l'anno, il totale delle uscite registrate da ogni
membro, ordinato per importo decrescente. Chi ha lasciato l'abitazione SHALL
comparire con i movimenti che aveva registrato, indicato come ex membro.

#### Scenario: Due membri
- **WHEN** nel 2027 Mario ha registrato uscite per 7.000 € e Anna per 5.600 €
- **THEN** il sistema restituisce Mario 7.000 € e Anna 5.600 €, in quest'ordine

#### Scenario: Ex membro
- **WHEN** Luca ha registrato uscite a febbraio 2027 e poi ha lasciato l'abitazione
- **THEN** Luca compare nella spesa per membro del 2027, indicato come ex membro

### Requirement: Scheda Dashboard
L'app SHALL mostrare nella scheda Dashboard, per l'abitazione corrente e l'anno
scelto: il totale delle uscite con la variazione sull'anno precedente, la spesa
mensile per categoria, il costo utenze per mese a confronto con l'anno precedente,
il costo unitario per utenza e la spesa per membro.

#### Scenario: Apertura
- **WHEN** l'utente apre la scheda Dashboard
- **THEN** vede i dati dell'anno corrente dell'abitazione corrente

#### Scenario: Cambio anno
- **WHEN** l'utente passa dal 2027 al 2026
- **THEN** tutte le sezioni annuali mostrano il 2026, confrontato con il 2025

#### Scenario: Cambio abitazione
- **WHEN** l'utente passa da "Casa Milano" a "Casa al mare" con il selettore
- **THEN** la dashboard si ricarica con i dati di "Casa al mare"

#### Scenario: Nessun dato
- **WHEN** l'abitazione non ha né movimenti né bollette nell'anno
- **THEN** l'app mostra un messaggio che invita a registrare movimenti e bollette, al posto dei grafici

### Requirement: Isolamento statistiche tra abitazioni
Il sistema MUST calcolare le statistiche solo sui dati dell'abitazione nella rotta,
e MUST rispondere 404 a un utente che non ne è membro.

#### Scenario: Utente non membro
- **WHEN** un utente che non è membro di "Casa al mare" chiama
  `GET /api/v1/abitazioni/{abitazioneId}/dashboard/spese` con l'Id di "Casa al mare"
- **THEN** il sistema risponde 404

#### Scenario: Dati di un'altra abitazione
- **WHEN** Mario è membro di "Casa Milano" e di "Casa al mare" e consulta la dashboard di "Casa Milano"
- **THEN** totali, categorie, utenze e membri riguardano solo i movimenti e le bollette di "Casa Milano"
