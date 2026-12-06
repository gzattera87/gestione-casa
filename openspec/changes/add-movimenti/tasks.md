## 1. Backend — dominio e DB

- [ ] 1.1 Aggiungere `Giroconto = 3` a `TipoMovimento`; CHECK su `Categoria.Tipo IN (1,2)`
- [ ] 1.2 Entità `Movimento` + configurazione EF, CHECK di coerenza, FK composite con AbitazioneId, CreatoDaUtenteId
- [ ] 1.3 Indici e migration `AddMovimenti`

## 2. Backend — API

- [ ] 2.1 Endpoint elenco mensile con filtri e totali
- [ ] 2.2 Endpoint get/crea/modifica/elimina
- [ ] 2.3 Validatore: importo > 0 e max 2 decimali, coerenza tipo/categoria, anagrafiche attive e dell'utente
- [ ] 2.4 Endpoint saldi per modalità
- [ ] 2.5 Attivare la logica elimina-o-disattiva su categorie e modalità (verifica uso)

## 3. Frontend

- [ ] 3.1 `MovimentiService` e modelli
- [ ] 3.2 Pagina Movimenti: selettore mese, totali, lista per giorno
- [ ] 3.3 Modale inserimento/modifica con segment tipo e valori proposti
- [ ] 3.4 Filtri (sheet) e ricerca testo
- [ ] 3.5 Saldi nella pagina Modalità di pagamento

## 4. Test

- [ ] 4.1 Validazioni importo e coerenza tipo/categoria → 400
- [ ] 4.2 Giroconto non incide su totali entrate/uscite
- [ ] 4.3 Calcolo saldo con saldo iniziale e movimenti anteriori esclusi
- [ ] 4.4 Riferimento a modalità di altra abitazione → 400; lettura movimento di altra abitazione → 404
- [ ] 4.6 Due membri vedono e modificano gli stessi movimenti; filtro per membro
- [ ] 4.5 Eliminazione categoria usata → disattivata
