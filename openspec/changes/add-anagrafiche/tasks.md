## 1. Backend — dominio e DB

- [ ] 1.1 Enum `TipoMovimento`, `TipoModalita` in Casa.Domain
- [ ] 1.2 Entità `Categoria` + configurazione EF (indice unique su lower(Nome))
- [ ] 1.3 Entità `ModalitaPagamento` + TitolareUtenteId + self-FK ContoAddebitoId + indice unique parziale su Predefinita
- [ ] 1.3b Indici UNIQUE (AbitazioneId, Id) per le FK composite
- [ ] 1.4 Migration `AddAnagrafiche`

## 2. Backend — API

- [ ] 2.1 Endpoint CRUD categorie + riordino
- [ ] 2.2 Endpoint CRUD modalità di pagamento + imposta predefinita
- [ ] 2.3 Validatori FluentValidation (lunghezze, colore esadecimale, carta → conto)
- [ ] 2.4 Logica elimina-o-disattiva (verifica uso nei movimenti, attiva dalla change add-movimenti)
- [ ] 2.5 Implementare `IDatiInizialiAbitazione` (categorie e modalità predefinite)
- [ ] 2.6 Validatore titolare: deve essere membro dell'abitazione

## 3. Frontend

- [ ] 3.1 Servizi Angular `CategorieService`, `ModalitaPagamentoService`
- [ ] 3.2 Pagina Categorie con segment Entrate/Uscite e riordino
- [ ] 3.3 Pagina Modalità di pagamento con predefinita
- [ ] 3.4 Modali crea/modifica con validazione

## 4. Test

- [ ] 4.1 Duplicato nome → 409 (categoria e modalità)
- [ ] 4.2 Una sola predefinita dopo cambi ripetuti
- [ ] 4.3 Carta collegata a non-conto → 400
- [ ] 4.4 Dati iniziali creati una volta sola per ogni nuova abitazione
- [ ] 4.5 Isolamento: dati di un'altra abitazione → 404; non membro → 404
- [ ] 4.6 Titolare non membro → 400
