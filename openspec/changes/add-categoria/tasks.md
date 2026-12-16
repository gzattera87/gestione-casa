# Tasks

## 1. Backend - Dati

- [x] 1.1 Aggiungere `CategoriaUtenza` (dominio, configurazione EF, `DbSet`), `Utenza.CategoriaUtenzaId`, `Bolletta.Conguaglio` e `Bolletta.QuotaConguaglio` come da design; verificare che la solution compili
- [x] 1.2 Creare la migration EF Core con indice `lower(Nome)`, popolamento "Spesa energetica", assegnazione a Luce/Gas e backfill dei conguagli; verificare con un test in `tests/Casa.Tests/Migrazioni` su dati preesistenti in due abitazioni
- [x] 1.3 Creare "Spesa energetica" in `DatiInizialiAnagrafiche`; verificare con un caso in `DatiInizialiTests`

## 2. Backend - API

- [x] 2.1 Endpoint CRUD `categorie-utenza` con validazione e disattivazione se usata (`IUsoAnagrafiche`); verificare con test xUnit per 400, 409, 204/200, riattivazione e 404 per non membro e altra abitazione
- [x] 2.2 Aggiungere `categoriaUtenzaId` a richiesta, DTO e verifiche delle utenze; verificare in `UtenzeTests` assegnazione, categoria disattivata e categoria di un'altra abitazione (400)
- [x] 2.3 Aggiungere `conguaglio` e `quotaConguaglio` a richiesta, validazione (diversa da zero, 12,2) e DTO delle bollette con la regola dell'importo negativo, anche per le bollette generate da ricorrenza; verificare in `BolletteTests` debito, credito, quota indicata, vuota, zero (400) e azzerata senza conguaglio, modifica di bolletta pagata e isolamento
- [x] 2.4 Estendere `dashboard/utenze` e `dashboard/costi-unitari` con categorie, mesi e conguagli; verificare in `UtenzeDashboardTests` somme uguali al totale, quota indicata o vuota ripartita sui mesi, "Senza categoria", solo anno precedente e isolamento

## 3. Frontend - Anagrafica e moduli

- [x] 3.1 Aggiornare `core/modelli.ts` e creare il servizio categorie utenze con cache offline; verificare con uno spec del servizio
- [x] 3.2 Pagina "Categorie utenze" e modale, con rotta e voce in Impostazioni; verificare con spec di elenco, mostra disattivate e blocco offline
- [x] 3.3 Campo Categoria nella modale utenza con «+ Nuovo…» (`lookup-nuovo`) e nome nell'elenco utenze; verificare in `utenza-modale.component.spec.ts` e nello spec della direttiva
- [x] 3.4 Toggle "Conguaglio" nella modale bolletta (bloccato attivo con importo negativo) campo "Quota conguaglio" visibile solo col toggle attivo, e indicazione nell'elenco; verificare negli spec di modale e pagina bollette

## 4. Frontend - Dashboard

- [x] 4.1 Sezione "Utenze per categoria" con totale, variazione, conguagli e invito se non ci sono categorie; verificare in `dashboard.page.spec.ts`
- [x] 4.2 Filtro per categoria su grafico mensile e costo unitario, con ritorno a "Tutte" al cambio abitazione; verificare con spec in `calcoli.spec.ts` e `dashboard.page.spec.ts`

## 5. Test di integrazione

- [x] 5.1 Aggiornare i mock e2e e aggiungere in `e2e/dashboard.spec.ts` il percorso di filtro per categoria; verificare che `dotnet test`, i test frontend, il lint e gli e2e passino
