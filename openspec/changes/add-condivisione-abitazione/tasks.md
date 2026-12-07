## 1. Backend — dominio e DB

- [x] 1.1 Entità `InvitoAbitazione` + configurazione + migration `AddCondivisioneAbitazione`
- [x] 1.2 Generatore di codici sicuri (RandomNumberGenerator, Base64Url)
- [x] 1.3 Verificare `ON DELETE CASCADE` da Abitazione verso tutte le tabelle di dominio

## 2. Backend — API

- [x] 2.1 Filtro/policy `AmministratoreAbitazione`
- [x] 2.2 Crea abitazione (con `IDatiInizialiAbitazione`), modifica, elimina
- [x] 2.3 Elenco membri, cambio ruolo, rimozione, abbandona
- [x] 2.4 Regola "almeno un Amministratore" con lock in transazione
- [x] 2.5 Inviti: genera, elenca, revoca
- [x] 2.6 Anteprima e accettazione invito, rate limiting
- [x] 2.7 Invalidazione della cache di appartenenza su rimozione/uscita/cambio ruolo

## 3. Frontend

- [x] 3.1 Pagina Abitazioni e dettaglio abitazione
- [x] 3.2 Pagina Membri con azioni per ruolo
- [x] 3.3 Generazione e condivisione invito
- [x] 3.4 Rotta `/invito/:codice` con flusso login → anteprima → accetta
- [x] 3.5 Conferma eliminazione con digitazione del nome
- [x] 3.6 Rewrite Firebase Hosting per i deep link

## 4. Test

- [x] 4.1 Membro → 403 su rinomina, inviti, gestione membri
- [x] 4.2 Invito scaduto/revocato/usato → 410; già membro → nessun duplicato
- [x] 4.3 Ultimo Amministratore non può uscire né declassarsi (409)
- [x] 4.4 Membro rimosso → 404 sulle rotte dell'abitazione
- [x] 4.5 Eliminazione abitazione cancella tutti i dati collegati
- [x] 4.6 Nuova abitazione riceve i dati iniziali
