# Tasks

Nessuna modifica al database: la change legge solo movimenti e bollette (design, Goals),
quindi niente migration EF Core.

## 1. Backend: modulo Dashboard e spese

- [x] 1.1 Creare `Casa.Api/Dashboard/DashboardDtos.cs` con i record di D1 e `DashboardEndpoints : IModuloAbitazione` (tag "Dashboard") registrato nel DI come gli altri moduli, con la validazione comune di `anno` (default anno corrente da `TimeProvider`, 2000–2100 → 400 `Problemi.NonValido`). Verifica: `dotnet build` verde e gli endpoint compaiono nell'OpenAPI di sviluppo.
- [x] 1.2 Implementare `GET /dashboard/spese` (D2): query aggregata sulle uscite di anno e anno precedente per (anno, mese, categoria), 12 mesi sempre presenti, riepilogo categorie anche disattivate. Verifica: test `Casa.Tests/Dashboard/SpeseTests.cs` (Testcontainers) per gli scenari "Uscite di gennaio" (entrate e giroconti esclusi), "Categoria disattivata", "Bolletta pagata" (conta nel mese del pagamento), "Mese senza movimenti", "Anno predefinito" e "Anno non valido".
- [x] 1.3 Aggiungere a `/dashboard/spese` il confronto con l'anno precedente (totale per mese e totale annuo). Verifica: test "Confronto mensile" con uscite 2026 e 2027 in `SpeseTests.cs`.
- [x] 1.4 Aggiungere a `/dashboard/spese` la spesa per membro (D2): totale per `CreatoDaUtenteId`, nome da `NomeVisualizzato` o email, `MembroAttuale`, ordine decrescente. Verifica: test "Due membri" ed "Ex membro" (membro rimosso dopo aver registrato uscite) in `SpeseTests.cs`.

## 2. Backend: utenze e costo unitario

- [x] 2.1 Implementare `GET /dashboard/utenze` (D3): lettura delle bollette che toccano anno e anno precedente, ripartizione con `RipartizioneMensile`, dettaglio per utenza nell'anno e totale mensile dell'anno precedente. Verifica: test `Casa.Tests/Dashboard/UtenzeDashboardTests.cs` per "Bolletta bimestrale" (58,33 € / 60,27 €), "Bolletta a cavallo d'anno", "Bolletta non pagata" e "Conguaglio a credito".
- [x] 2.2 Implementare `GET /dashboard/costi-unitari` (D4): parametri `dal`/`al` `yyyy-MM` con default ultimi 24 mesi, intervallo invertito o malformato → 400, una serie per utenza con unità di misura, punti con costo a 4 decimali. Verifica: test `Casa.Tests/Dashboard/CostiUnitariTests.cs` per "Andamento luce e gas", "Bollette escluse" (senza consumo, a credito) e "Intervallo invertito".
- [x] 2.3 Test di isolamento per i tre endpoint. Verifica: `Casa.Tests/Dashboard/IsolamentoDashboardTests.cs` con "Utente non membro" (404 su `/spese`, `/utenze`, `/costi-unitari`) e "Dati di un'altra abitazione" (Mario membro di due case, dati della seconda assenti dai totali, dalle categorie, dalle utenze e dai membri); `dotnet test` verde.

## 3. Frontend: dati e calcoli

- [x] 3.1 Aggiungere i modelli della dashboard a `core/modelli.ts` e creare `dashboard/dashboard.service.ts` con `spese(anno)`, `utenze(anno)`, `costiUnitari(dal?, al?)` su `AbitazioneCorrenteService.urlApi('dashboard/...')`. Verifica: `dashboard.service.spec.ts` (Vitest + `HttpTestingController`) controlla URL e parametri delle tre chiamate.
- [x] 3.2 Creare `dashboard/calcoli.ts` con le funzioni pure: variazione percentuale (null se l'anno precedente è 0), prime 6 categorie dell'anno + "Altro", raggruppamento delle serie di costo unitario per unità di misura. Verifica: `calcoli.spec.ts` copre +5,0% (12.600 vs 12.000), anno precedente a zero, accorpamento in "Altro" e due utenze luce nello stesso grafico €/kWh.

## 4. Frontend: grafici con Chart.js

- [x] 4.1 Aggiungere `chart.js` v4 a `package.json` (versione fissata, niente `ng2-charts`) e creare `shared/grafici/chart-setup.ts` con la registrazione selettiva di D6. Verifica: `npm run build` verde, Chart.js presente solo nel chunk lazy della Dashboard e non in `main` (controllo con `stats.json` / output della build), budget di `angular.json` rispettati.
- [x] 4.2 Creare `shared/grafici/config-barre.ts`: funzione pura che da etichette, serie impilate, confronto opzionale, colori del tema e larghezza restituisce la `ChartConfiguration` (assi a categorie, tick a una lettera sotto i 400 px, tooltip in € `it-IT`, palette di riserva, animazioni off con riduzione del movimento). Verifica: `config-barre.spec.ts` controlla 12 etichette, una dataset per serie con `stack` comune, la dataset di confronto solo se passata, colore della categoria rispettato e formato "58,33 €" del tooltip.
- [x] 4.3 Creare `shared/grafici/config-linee.ts`: una dataset per serie, asse X a categorie con le etichette dei periodi, tick e tooltip con l'unità (€/kWh a 4 decimali). Verifica: `config-linee.spec.ts` con due serie di tre e due punti controlla dataset, etichette e formato "0,2824 €/kWh".
- [x] 4.4 Creare `grafico-barre.component` e `grafico-linee.component` (D6): input nostri senza tipi Chart.js, `Chart` creato in `afterNextRender`, aggiornato da un `effect` sugli input e al cambio di tema, distrutto con `DestroyRef`; `role="img"`, `aria-label` di riepilogo e tabella dati visivamente nascosta. Verifica: test Vitest con il costruttore `Chart` simulato (creazione una volta, `update` al cambio di input, `destroy` alla distruzione) e controllo di `aria-label` e righe della tabella.

## 5. Frontend: pagina Dashboard

- [x] 5.1 Sostituire il segnaposto di `dashboard/dashboard.page` con la pagina di D5: selettore anno ‹ › (non oltre l'anno corrente), caricamento parallelo dei tre endpoint, ricarica al cambio di anno e di abitazione, pull-to-refresh, toast d'errore con "Riprova". Verifica: `dashboard.page.spec.ts` per "Apertura" (anno corrente), "Cambio anno" (2026 con confronto 2025) e "Cambio abitazione" (nuove chiamate con il nuovo Id).
- [x] 5.2 Montare le sezioni: riepilogo con totale e variazione, spesa mensile per categoria ("per data di pagamento"), utenze per mese con anno precedente ("per periodo di consumo"), costo unitario per unità di misura, spesa per membro ("Uscite registrate da", ex membri in grigio); stato vuoto quando non ci sono né uscite né bollette. Verifica: `dashboard.page.spec.ts` per "Nessun dato" (messaggio al posto dei grafici) e per la presenza delle cinque sezioni con dati; `npm run lint` e `npm run test:unit` verdi.

## 6. Verifica end-to-end

- [x] 6.1 Aggiungere `e2e/dashboard.spec.ts` (Playwright, backend simulato con `page.route` come in `sblocco-biometrico.spec.ts`): apertura della scheda, cambio anno, stato vuoto, nessuna sovrapposizione di etichette a 360 px di larghezza (screenshot). Verifica: `npm run test:e2e` verde.
- [x] 6.2 Prova manuale sul deploy DEV con dati reali: i totali dell'anno in "Spesa mensile" coincidono con la somma delle uscite mostrate nella scheda Movimenti mese per mese, e il totale utenze dell'anno coincide con le bollette ripartite a mano su un caso a cavallo d'anno; tema chiaro e scuro leggibili. Annotare l'esito nella PR.

## Workflow follow-up

- Aggiornare `LEGGIMI-OPENSPEC.md` togliendo `add-dashboard` dalle prossime change dopo il merge.
- Archiviare la change con `/opsx:archive` dopo la review.
