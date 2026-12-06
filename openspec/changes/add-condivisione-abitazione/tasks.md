## 1. Backend — dominio e DB

- [ ] 1.1 Entità `InvitoAbitazione` + configurazione + migration `AddCondivisioneAbitazione`
- [ ] 1.2 Generatore di codici sicuri (RandomNumberGenerator, Base64Url)
- [ ] 1.3 Verificare `ON DELETE CASCADE` da Abitazione verso tutte le tabelle di dominio

## 2. Backend — API

- [ ] 2.1 Filtro/policy `AmministratoreAbitazione`
- [ ] 2.2 Crea abitazione (con `IDatiInizialiAbitazione`), modifica, elimina
- [ ] 2.3 Elenco membri, cambio ruolo, rimozione, abbandona
- [ ] 2.4 Regola "almeno un Amministratore" con lock in transazione
- [ ] 2.5 Inviti: genera, elenca, revoca
- [ ] 2.6 Anteprima e accettazione invito, rate limiting
- [ ] 2.7 Invalidazione della cache di appartenenza su rimozione/uscita/cambio ruolo

## 3. Frontend

- [ ] 3.1 Pagina Abitazioni e dettaglio abitazione
- [ ] 3.2 Pagina Membri con azioni per ruolo
- [ ] 3.3 Generazione e condivisione invito
- [ ] 3.4 Rotta `/invito/:codice` con flusso login → anteprima → accetta
- [ ] 3.5 Conferma eliminazione con digitazione del nome
- [ ] 3.6 Rewrite Firebase Hosting per i deep link

## 4. Test

- [ ] 4.1 Membro → 403 su rinomina, inviti, gestione membri
- [ ] 4.2 Invito scaduto/revocato/usato → 410; già membro → nessun duplicato
- [ ] 4.3 Ultimo Amministratore non può uscire né declassarsi (409)
- [ ] 4.4 Membro rimosso → 404 sulle rotte dell'abitazione
- [ ] 4.5 Eliminazione abitazione cancella tutti i dati collegati
- [ ] 4.6 Nuova abitazione riceve i dati iniziali
