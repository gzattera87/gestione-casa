## 1. Backend — dominio e DB

- [x] 1.1 Enum `TipoUtenza`, `UnitaMisura`; calcolo `StatoBolletta`
- [x] 1.2 Entità `Utenza` + configurazione EF
- [x] 1.3 Entità `Bolletta` + CHECK + FK verso Movimento (unique)
- [x] 1.4 Funzione di dominio `RipartizioneMensile`
- [x] 1.5 Migration `AddUtenzeBollette`

## 2. Backend — API

- [x] 2.1 CRUD utenze con unità proposta per tipo
- [x] 2.2 CRUD bollette con avviso sovrapposizione
- [x] 2.3 Pagamento e annullamento in transazione, creazione/eliminazione movimento
- [x] 2.4 Sincronizzazione importo/data su movimento collegato in modifica
- [x] 2.5 Blocco eliminazione/modifica diretta di movimento collegato (409) in `movimenti`

## 3. Frontend

- [x] 3.1 Servizi `UtenzeService`, `BolletteService`
- [x] 3.2 Pagina Utenze in Impostazioni
- [x] 3.3 Scheda Bollette con ordinamento per stato e filtri
- [x] 3.4 Modulo bolletta con costo unitario live
- [x] 3.5 Modale "Paga" con modalità abituale proposta

## 4. Test

- [x] 4.1 Pagamento crea movimento corretto; annullamento lo elimina
- [x] 4.2 Conguaglio negativo → movimento di entrata
- [x] 4.3 Stato: in scadenza (7 gg), scaduta, pagata
- [x] 4.4 RipartizioneMensile su periodo bimestrale e a cavallo d'anno
- [x] 4.5 Movimento collegato non eliminabile da /movimenti (409)
- [x] 4.6 Isolamento: bolletta di altra abitazione → 404, nessun movimento creato
- [x] 4.7 Pagamento con modalità di altra abitazione → 400
