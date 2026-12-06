## ADDED Requirements

### Requirement: Saldo corrente per modalità
Il sistema SHALL calcolare per ogni modalità attiva il saldo corrente come:
saldo iniziale + entrate − uscite + giroconti in ingresso − giroconti in uscita,
considerando solo i movimenti con data uguale o successiva alla data del saldo iniziale.

#### Scenario: Calcolo saldo
- **WHEN** "Conto corrente" ha saldo iniziale 1.000,00 €, un'entrata di 2.000,00 €,
  un'uscita di 300,00 € e un giroconto in uscita di 100,00 €
- **THEN** il saldo corrente di "Conto corrente" è 2.600,00 €

#### Scenario: Movimenti precedenti al saldo iniziale
- **WHEN** esiste un movimento con data anteriore alla data del saldo iniziale
- **THEN** quel movimento non incide sul saldo corrente

#### Scenario: Consultazione saldi
- **WHEN** l'utente apre Impostazioni → Modalità di pagamento
- **THEN** vede il saldo corrente accanto a ciascuna modalità e il totale complessivo
