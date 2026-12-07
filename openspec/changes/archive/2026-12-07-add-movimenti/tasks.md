## 1. Backend — dominio e DB

- [x] 1.1 Aggiungere `Giroconto = 3` a `TipoMovimento`; CHECK su `Categoria.Tipo IN (1,2)`
- [x] 1.2 Entità `Movimento` + configurazione EF, CHECK di coerenza, FK composite con AbitazioneId, CreatoDaUtenteId
- [x] 1.3 Indici e migration `AddMovimenti`

## 2. Backend — API

- [x] 2.1 Endpoint elenco mensile con filtri e totali
- [x] 2.2 Endpoint get/crea/modifica/elimina
- [x] 2.3 Validatore: importo > 0 e max 2 decimali, coerenza tipo/categoria, anagrafiche attive e dell'utente
- [x] 2.4 Endpoint saldi per modalità
- [x] 2.5 Attivare la logica elimina-o-disattiva su categorie e modalità (verifica uso)

## 3. Frontend

- [x] 3.1 `MovimentiService` e modelli
- [x] 3.2 Pagina Movimenti: selettore mese, totali, lista per giorno
- [x] 3.3 Modale inserimento/modifica con segment tipo e valori proposti
- [x] 3.4 Filtri (sheet) e ricerca testo
- [x] 3.5 Saldi nella pagina Modalità di pagamento

## 4. Test

- [x] 4.1 Validazioni importo e coerenza tipo/categoria → 400
- [x] 4.2 Giroconto non incide su totali entrate/uscite
- [x] 4.3 Calcolo saldo con saldo iniziale e movimenti anteriori esclusi
- [x] 4.4 Riferimento a modalità di altra abitazione → 400; lettura movimento di altra abitazione → 404
- [x] 4.6 Due membri vedono e modificano gli stessi movimenti; filtro per membro
- [x] 4.5 Eliminazione categoria usata → disattivata
