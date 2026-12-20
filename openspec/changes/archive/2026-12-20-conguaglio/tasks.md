# Tasks

## 1. Backend

- [x] 1.1 Aggiungere `Bolletta.ImportoMovimento` (ignorata in `BollettaConfigurazione`) e usarla in `AllineaMovimento`; verificare con test di dominio: 300/120 → 180, senza quota, quota negativa, credito, quota ≥ importo → importo pieno
- [x] 1.2 Aggiungere in `BolletteEndpoints` la validazione "quota positiva minore dell'importo"; verificare in `BolletteTests` il 400 su `quotaConguaglio` per quota uguale e superiore, e che quota negativa e bolletta a credito restino accettate
- [x] 1.3 Aggiungere in `BolletteTests` i casi di pagamento con quota, modifica e rimozione del conguaglio su bolletta pagata, ripartizione 90/90 e 404 da un'altra abitazione; verificare con `dotnet test`

## 2. Database

- [x] 2.1 Creare la migrazione EF Core di soli dati che ricalcola `Movimento.Importo` e `QuotaMovimento.Importo` (design: Migrazione dati), con `Down`; verificare che lo snapshot del modello non cambi
- [x] 2.2 Aggiungere il test in `Migrazioni` (due abitazioni, quote 200/100 → 120/60, centesimi residui, quota ≥ importo, bolletta non pagata, movimento non di bolletta, `Down`); verificare che passi

## 3. Frontend

- [x] 3.1 Aggiungere `importoMovimento(bolletta)` e mostrare in `pagamento-modale` l'importo che verrà registrato quando differisce da quello della bolletta; verificare con test 300/120 → 180 e gli altri casi di 1.1
- [x] 3.2 In `bolletta-modale` segnalare la quota positiva ≥ importo e aggiornare il testo d'aiuto della quota e la nota sulla bolletta pagata; verificare con test che il salvataggio sia bloccato e il messaggio visibile

## 4. Verifica finale

- [ ] 4.1 Eseguire i test di backend e frontend e provare in locale: bolletta 300 con quota 120, pagamento, controllo di Movimenti (180), totale del mese e saldo del conto

## Workflow follow-up

- Prima del deploy creare un branch/backup Neon; dopo il deploy controllare saldi dei conti e saldi tra membri.
