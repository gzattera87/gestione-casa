## 1. Backend — dominio e DB

- [ ] 1.1 Enum `TipoUtenza`, `UnitaMisura`; calcolo `StatoBolletta`
- [ ] 1.2 Entità `Utenza` + configurazione EF
- [ ] 1.3 Entità `Bolletta` + CHECK + FK verso Movimento (unique)
- [ ] 1.4 Funzione di dominio `RipartizioneMensile`
- [ ] 1.5 Migration `AddUtenzeBollette`

## 2. Backend — API

- [ ] 2.1 CRUD utenze con unità proposta per tipo
- [ ] 2.2 CRUD bollette con avviso sovrapposizione
- [ ] 2.3 Pagamento e annullamento in transazione, creazione/eliminazione movimento
- [ ] 2.4 Sincronizzazione importo/data su movimento collegato in modifica
- [ ] 2.5 Blocco eliminazione/modifica diretta di movimento collegato (409) in `movimenti`

## 3. Frontend

- [ ] 3.1 Servizi `UtenzeService`, `BolletteService`
- [ ] 3.2 Pagina Utenze in Impostazioni
- [ ] 3.3 Scheda Bollette con ordinamento per stato e filtri
- [ ] 3.4 Modulo bolletta con costo unitario live
- [ ] 3.5 Modale "Paga" con modalità abituale proposta

## 4. Test

- [ ] 4.1 Pagamento crea movimento corretto; annullamento lo elimina
- [ ] 4.2 Conguaglio negativo → movimento di entrata
- [ ] 4.3 Stato: in scadenza (7 gg), scaduta, pagata
- [ ] 4.4 RipartizioneMensile su periodo bimestrale e a cavallo d'anno
- [ ] 4.5 Movimento collegato non eliminabile da /movimenti (409)
- [ ] 4.6 Isolamento: bolletta di altra abitazione → 404, nessun movimento creato
- [ ] 4.7 Pagamento con modalità di altra abitazione → 400
