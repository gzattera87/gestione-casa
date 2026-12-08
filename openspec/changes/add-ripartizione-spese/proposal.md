# Proposal

## Why

Nelle abitazioni condivise (coppia con conti separati, coinquilini, casa al mare in
comune con i parenti) le spese comuni le paga ora l'uno ora l'altro. L'app sa già chi ha
registrato ogni spesa e di chi è ogni carta, ma non sa dire la cosa che interessa davvero:
chi deve quanto a chi. Oggi si fa a mano con un foglio di calcolo o con Splitwise,
inserendo le spese due volte.

## What Changes

- **Ripartizione attivabile per abitazione** dall'Amministratore, con una data di inizio
  (le spese precedenti non contano) e le **quote predefinite** dei membri (pesi: 50/50,
  60/40, 1/1/1...).
- Su ogni uscita: **chi ha pagato** (proposto: il titolare della modalità usata; nessuno se
  la modalità è comune, es. il conto cointestato) e **come si divide**: secondo le quote
  predefinite, "solo mia" (spesa personale, non si divide) o importi personalizzati per
  membro. Le quote vengono fissate al salvataggio: cambiare i pesi in seguito non riscrive
  il passato.
- **Saldi tra i membri**: quanto ognuno ha pagato per gli altri e quanto deve, con il saldo
  netto e i **trasferimenti suggeriti** per pareggiare con il minor numero di pagamenti
  ("Anna deve 120,00 € a Mario").
- **Regolamenti**: si registra "Anna ha dato 120 € a Mario" per azzerare il debito. Non è
  una spesa della casa e non compare nei movimenti né in dashboard.
- Gli ex membri restano nei saldi finché il loro saldo non è zero.
- Bollette pagate, movimenti ricorrenti e importati si ripartiscono come le altre uscite.

## Capabilities

### New Capabilities
- `ripartizione-spese`: impostazioni e quote, pagatore e divisione delle uscite, saldi,
  trasferimenti suggeriti e regolamenti tra membri.

### Modified Capabilities
<!-- Nessun requisito esistente cambia: i campi nuovi di un'uscita sono opzionali e definiti nella nuova capability. -->

## Impact

- **Backend**: colonne su `Abitazione` (ripartizione attiva e data di inizio) e su
  `Movimento` (`PagatoDaUtenteId`, `Divisione`), nuove tabelle `QuotaMembro`,
  `QuotaMovimento`, `Regolamento`; migration EF Core; modulo `Casa.Api/Ripartizione/`;
  `MovimentiEndpoints` e pagamento bollette calcolano le quote al salvataggio.
- **Frontend**: sezione "Chi ha pagato / Dividi" nel modale movimento (solo con
  ripartizione attiva), nuova pagina "Conti tra membri" raggiungibile dalla Dashboard e
  dalle Impostazioni dell'abitazione, modale regolamento.
- **Test**: xUnit + Testcontainers per quote, arrotondamenti, saldi, trasferimenti
  suggeriti, ex membri e isolamento; Vitest per modale e pagina.
- Nessuna dipendenza nuova. API solo con aggiunte.
