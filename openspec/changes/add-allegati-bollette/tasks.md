# Tasks

## 0. Infrastruttura

- [ ] 0.1 Portare il progetto Firebase `gestione-casa-69336` al piano Blaze, estendere il budget alert, creare il bucket predefinito di Storage in EU. Verifica: il bucket compare in console Firebase → Storage.
- [ ] 0.2 Creare `frontend/storage.rules` "deny all" (design D2), referenziarlo in `firebase.json` e deployarlo (`firebase deploy --only storage`); aggiungerlo al workflow `frontend.yml`. Verifica: lettura di prova con l'SDK web da un utente autenticato → `storage/unauthorized`.
- [ ] 0.3 Concedere `roles/storage.objectAdmin` sul bucket al service account di runtime di Cloud Run; documentare in `docs/allegati-bollette.md`. Verifica: `gcloud storage buckets get-iam-policy gs://<bucket>`.

## 1. Backend: modello e migration

- [ ] 1.1 Entità `AllegatoBolletta : Entita, IDiAbitazione` e configurazione EF (D1): check su tipo e dimensione, UNIQUE su `Percorso`, FK composita cascade verso `Bolletta` (chiave alternativa se assente), indice `(AbitazioneId, BollettaId)`. Verifica: `dotnet build` verde.
- [ ] 1.2 Migration `AddAllegatiBollette`, revisione SQL, applicazione locale. Verifica: `dotnet test` verde; test DB: eliminare la bolletta elimina le righe allegato; dimensione 0 rifiutata dal check.

## 2. Backend: archivio file

- [ ] 2.1 `IArchivioFile` con `ArchivioMemoria` e `ArchivioCloudStorage` (`Google.Cloud.Storage.V1`, configurazione `Archivio:Bucket` ed `Archivio:Endpoint` opzionale) (D3); `CasaApiFactory` usa la memoria. Verifica: build.
- [ ] 2.2 Test dell'implementazione GCS con Testcontainers `fsouza/fake-gcs-server`: salva, apri, elimina (idempotente), elimina prefisso.

## 3. Backend: endpoint

- [ ] 3.1 `Casa.Api/Bollette/AllegatiEndpoints : IModuloAbitazione` con GET elenco e POST multipart (D4): limite 10 MB sulla rotta, riconoscimento dei magic byte, SHA-256, limite 5 con lock sulla bolletta, compensazione in caso di errore. Verifica: test "PDF della bolletta", "Tipo non ammesso" (anche file rinominato), "File troppo grande" (413), "Limite di allegati", "Documento già allegato".
- [ ] 3.2 GET contenuto in streaming con gli header di D5 e DELETE. Verifica: test che confrontano i byte scaricati, controllano `Content-Disposition` con nome accentato e `nosniff`; "Eliminazione di un allegato" (contenuto poi 404).
- [ ] 3.3 Eliminazione dei file alla cancellazione della bolletta e dell'abitazione (D6). Verifica: test "Eliminazione della bolletta" ed "Eliminazione dell'abitazione" con `ArchivioMemoria` vuoto alla fine.
- [ ] 3.4 `numeroAllegati` in `BollettaDto` (elenco e dettaglio). Verifica: test sull'elenco bollette.
- [ ] 3.5 Test di isolamento in `Bollette/IsolamentoAllegatiTests.cs`: non membro → 404; allegato di altra abitazione → 404; allegato di altra bolletta → 404; senza token → 401.

## 4. Frontend

- [ ] 4.1 Modelli (`Allegato`, `numeroAllegati` su `Bolletta`) e `bollette/allegati.service.ts` (elenco, carica con progresso, scarica come Blob, elimina). Verifica: spec Vitest su URL, `FormData` ed eventi di progresso.
- [ ] 4.2 `shared/comprimi-immagine.ts` (D8). Verifica: spec Vitest con canvas simulato: immagine 4000×3000 → 2000×1500 JPEG; PDF invariato; immagine piccola invariata.
- [ ] 4.3 `bollette/allegati-bolletta.component` (elenco, Allega PDF, Scatta foto, progresso, elimina con conferma, errori 409/413/415 con messaggi chiari) inserito nel modale bolletta, con "Salva e allega" per le bollette nuove. Verifica: spec del componente.
- [ ] 4.4 Visualizzazione: modale immagine a schermo intero, PDF in nuova scheda o condivisione; graffetta con numero nell'elenco bollette. Verifica: spec della pagina bollette per "Indicatore nell'elenco".

## 5. Verifica integrata

- [ ] 5.1 `e2e/allegati.spec.ts` (backend simulato): allega un PDF, lo vede in elenco, lo elimina. Verifica: `npm run test:e2e` verde.
- [ ] 5.2 `dotnet test backend/Casa.sln`, `npm run lint`, `npm run test:unit` verdi.
- [ ] 5.3 Prova manuale su DEV: foto da Android e da iPhone (orientamento corretto, peso < 1,5 MB), PDF da 5 MB, apertura da un secondo membro, eliminazione bolletta → oggetti spariti dal bucket.
- [ ] 5.4 `openspec validate add-allegati-bollette --strict` senza errori.

## Workflow follow-up

- Aggiornare `LEGGIMI-OPENSPEC.md` (modello dati) dopo il merge.
- Archiviare con `/opsx:archive add-allegati-bollette`.
