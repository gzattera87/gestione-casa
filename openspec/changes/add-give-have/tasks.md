# Tasks

## 1. Backend – Modello dati e migration

- [x] 1.1 Aggiungere `TipoVoceDareAvere` (`Debito = 1`, `Credito = 2`) ed entità `VoceDareAvere` in `Casa.Domain` (D1), con navigazione inversa `Movimento.VoceDareAvere`; verificare che la solution compili
- [x] 1.2 Aggiungere il metodo di dominio `VoceDareAvere.CreaMovimento(data, modalitaId, categoriaId)` (tipo, importo, descrizione "Debito verso …"/"Credito da …" + " – descrizione", troncata a 200) con test unitari xUnit su tipo e descrizione
- [x] 1.3 Aggiungere `CategoriaDebitiId` e `CategoriaCreditiId` su `Abitazione` e configurare in `AbitazioneConfigurazione` le FK composite verso `Categoria(AbitazioneId, Id)` NO ACTION (D2); verificare la build
- [x] 1.4 Creare `VoceDareAvereConfigurazione` (colonne, check constraint, indici, FK composita verso `Movimento`) e registrare il `DbSet` in `CasaDbContext`; verificare la build
- [x] 1.5 Generare la migration EF Core `AddDareAvere` e aggiungere in `tests/Migrazioni` il test che la applica su PostgreSQL (Testcontainers) e verifica tabella, colonne e vincoli
- [x] 1.6 Test di infrastruttura: cancellazione di un'abitazione con impostazioni dare/avere valorizzate e voci saldate riesce senza errori di FK

## 2. Backend – Impostazioni e categorie

- [x] 2.1 Estendere `UsoAnagraficheMovimenti.CategoriaUsataAsync` per considerare le categorie configurate su `Abitazione` (D3); test: eliminare una categoria configurata ma senza movimenti la disattiva
- [x] 2.2 Endpoint `GET/PUT /dare-avere/impostazioni` con DTO, validator e `RichiedeAmministratore()` sulla PUT (D6); test di integrazione: configurazione ok, tipo sbagliato → 400 sul campo, Membro → 403, categoria di un'altra abitazione → 400, categoria disattivata invariata accettata

## 3. Backend – Voci dare/avere

- [x] 3.1 Creare il modulo `Casa.Api/DareAvere/DareAvereEndpoints.cs` (`IModuloAbitazione`) con DTO, `VoceDareAvereRichiestaValidator` e helper `Proprie(query, utenteId)`
- [x] 3.2 Implementare `GET /` con filtro `stato` e totali delle voci aperte, e `GET /{id}`; test: totali indipendenti dal filtro, ordinamento per data decrescente, voce di altro membro non elencata e 404 per Id
- [x] 3.3 Implementare `POST /`, `PUT /{id}` (409 se saldata) e `DELETE /{id}` (elimina anche il movimento collegato); test di validazione (importo, controparte), modifica, eliminazione saldata, accesso a voce altrui → 404
- [x] 3.4 Implementare `GET /controparti?testo=` (distinte, max 10, case-insensitive, solo voci proprie); test che non restituisca controparti di altri membri

## 4. Backend – Saldo e movimento collegato

- [x] 4.1 Implementare `POST /{id}/saldo` secondo D4 (verifiche, ripartizione Personale per le uscite, transazione, `avvisiSoglia`); test: saldo debito → uscita nella categoria debiti con descrizione e autore corretti, saldo credito → entrata nella categoria crediti
- [x] 4.2 Test sui casi di errore del saldo: voce già saldata → 409, categoria non configurata o disattivata → 409, modalità disattivata o di altra abitazione → 400, credito su modalità di altri → 400, voce di altra abitazione → 404; in ogni caso nessun movimento creato
- [x] 4.3 Test ripartizione: con ripartizione attiva il debito saldato ha pagatore il proprietario e divisione Personale e non genera debiti tra membri
- [x] 4.4 Implementare `DELETE /{id}/saldo`; test: movimento eliminato e voce di nuovo aperta, voce aperta → 409
- [x] 4.5 In `MovimentiEndpoints` bloccare modifica ed eliminazione dei movimenti collegati a una voce (409) e aggiungere `daDareAvere` al `MovimentoDto` (D5); test di integrazione su PUT/DELETE → 409 e sul flag nel dettaglio e nell'elenco

## 5. Frontend

- [x] 5.1 Aggiungere modelli e `dare-avere.service.ts` (elenco, CRUD, saldo, annullamento, controparti, impostazioni) con spec del servizio sulle chiamate HTTP
- [x] 5.2 Aggiungere la tab Dare/Avere in `tabs.page.html` e la rotta `/tabs/dare-avere` in `tabs.routes.ts`; aggiornare `tabs.page.spec.ts`
- [x] 5.3 Creare `dare-avere.page` (segment Aperte/Saldate/Tutte, card totali, elenco con azioni) con spec: totali mostrati, filtro, azioni diverse per voci aperte e saldate
- [x] 5.4 Creare `voce-modale.component` (nuova/modifica, suggerimenti controparte) con spec sulla validazione e sui suggerimenti
- [x] 5.5 Creare `saldo-modale.component` (data di oggi, modalità proposta, avviso se la categoria non è configurata, visualizzazione `avvisiSoglia`) con spec sulla proposta della modalità e sull'avviso
- [x] 5.6 Creare `impostazioni-dare-avere.page` sotto `/tabs/impostazioni/abitazioni/:id/dare-avere` con collegamento dalla pagina abitazione, select filtrate per tipo, sola lettura per i Membri; spec sui due ruoli
- [x] 5.7 Nel modulo/dettaglio movimento mostrare i movimenti con `daDareAvere` in sola lettura con la nota "Generato dal saldo di una voce dare/avere"; aggiornare la spec del componente
- [x] 5.8 Gestire gli errori 409 (categoria non configurata, voce saldata) con messaggi chiari tramite `core/errori.ts`; spec sul messaggio mostrato

## 6. Verifica d'insieme

- [x] 6.1 Eseguire `dotnet test` e i test Angular, poi `openspec validate add-give-have --strict`; verificare che passino tutti
- [ ] 6.2 Prova manuale nell'app: configurare le categorie, creare un debito e un credito, saldarli, controllare i movimenti generati nella scheda Movimenti (anche con un secondo membro), annullare un saldo
