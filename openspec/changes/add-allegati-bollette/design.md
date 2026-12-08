# Design

## Context

- `Bolletta` appartiene all'abitazione (`IDiAbitazione`), è creata da un membro
  (`CreatoDaUtenteId`) e si gestisce in `Casa.Api/Bollette/BolletteEndpoints.cs`;
  frontend `bollette/bolletta-modale.component` e `bollette.page`.
- Il progetto Firebase `gestione-casa-69336` ha `storageBucket:
  gestione-casa-69336.firebasestorage.app` nella configurazione web, ma lo Storage non è
  ancora in uso. Dal 2024 Google richiede il piano Blaze per creare e usare il bucket
  predefinito di Cloud Storage for Firebase; i bucket `*.firebasestorage.app` seguono i
  prezzi di Cloud Storage, con fascia "Always Free" solo nelle regioni USA.
- Cloud Run (progetto `gestione-casa-api-516923`) ha un limite di 32 MB per richiesta
  HTTP/1.
- Eliminare un'abitazione cancella a cascata i suoi dati nel database
  (`GestioneAbitazioniEndpoints`).

## Goals / Non-Goals

**Goals:**
- Un documento leggibile solo dai membri dell'abitazione, con le stesse regole di accesso
  delle API.
- Nessun file orfano visibile e nessun riferimento a file inesistenti.
- Foto da telefono di peso contenuto.

**Non-Goals:**
- Lettura automatica (OCR) degli importi dalla bolletta: possibile change successiva.
- Allegati ai movimenti generici.
- Versioning o cestino degli allegati eliminati.
- Accesso diretto dal client a Firebase Storage con regole basate sui membri (richiederebbe
  custom claims sincronizzati con il database).

## Decisions

### D1. Tabella `AllegatoBolletta`

| Colonna | Tipo | Vincoli |
|---|---|---|
| `Id` | int | PK, IDENTITY |
| `AbitazioneId` | int | NOT NULL, FK → Abitazione (Cascade) |
| `BollettaId` | int | NOT NULL, FK composita `(AbitazioneId, BollettaId)` → Bolletta, Cascade |
| `NomeFile` | varchar(200) | NOT NULL, nome originale ripulito |
| `TipoContenuto` | varchar(100) | NOT NULL, `IN ('application/pdf','image/jpeg','image/png','image/webp')` |
| `Dimensione` | bigint | NOT NULL, `> 0 AND <= 10485760` |
| `Percorso` | varchar(300) | NOT NULL, UNIQUE (nome dell'oggetto nel bucket) |
| `Sha256` | char(64) | NOT NULL |
| `CreatoDaUtenteId` | int | NOT NULL, FK → Utente, NoAction |
| `CreatoIl`, `ModificatoIl` | timestamptz | audit |

Indice `(AbitazioneId, BollettaId)`. Chiave alternativa `(AbitazioneId, Id)` su `Bolletta`
se non già presente. `Percorso` = `abitazioni/{abitazioneId}/bollette/{bollettaId}/{uuid}`
con estensione: l'uuid è solo un nome di oggetto non indovinabile, non una chiave del
database. Il limite di 5 allegati per bolletta è verificato dall'endpoint dentro la
transazione (con `SELECT … FOR UPDATE` sulla bolletta per evitare il sesto in parallelo).

### D2. Accesso solo tramite backend

Il client carica (`multipart/form-data`) e scarica attraverso l'API; il backend parla con
il bucket con le credenziali del service account di runtime. Le regole Storage sono:

```
rules_version = '2';
service firebase.storage { match /b/{bucket}/o { match /{allPaths=**} { allow read, write: if false; } } }
```

*Alternative*: URL firmati V4 per upload/download diretti (scartata per ora: serve la
firma tramite IAM `signBlob` e un passo di conferma dopo l'upload; utile solo se i file
diventassero grandi); accesso diretto con Firebase SDK e custom claims (vedi Non-Goals).

### D3. `IArchivioFile`

```csharp
interface IArchivioFile {
  Task SalvaAsync(string percorso, Stream contenuto, string tipo, CancellationToken ct);
  Task<Stream> ApriAsync(string percorso, CancellationToken ct);   // FileNotFound → 404
  Task EliminaAsync(string percorso, CancellationToken ct);         // idempotente
  Task EliminaPrefissoAsync(string prefisso, CancellationToken ct);
}
```

- `ArchivioCloudStorage` (`Google.Cloud.Storage.V1`, bucket da `Archivio:Bucket`).
  Il service account di runtime riceve `roles/storage.objectAdmin` **solo sul bucket**.
- `ArchivioMemoria` per i test API; test dell'implementazione GCS contro il container
  `fsouza/fake-gcs-server` (Testcontainers), con `Archivio:Endpoint` configurabile.
- Cambiare bucket (es. un bucket GCS nel progetto dell'API invece di quello Firebase) è
  solo configurazione: utile se il passaggio a Blaze del progetto Firebase non fosse
  accettabile.

### D4. Caricamento

`POST /bollette/{id}/allegati`, campo `file`. Ordine:
1. Bolletta esistente nell'abitazione (altrimenti 404); meno di 5 allegati (altrimenti 409).
2. Dimensione ≤ 10 MB (Kestrel `MaxRequestBodySize` 11 MB sulla rotta, `RequestFormLimits`):
   oltre → 413.
3. Tipo reale dai primi byte (`%PDF-`, `FF D8 FF`, `89 50 4E 47`, `RIFF…WEBP`), che deve
   coincidere con un tipo ammesso; l'header `Content-Type` del client non conta. Altrimenti
   415.
4. Calcolo SHA-256 mentre si scrive nel bucket; poi inserimento della riga. Se il salvataggio
   della riga fallisce, si elimina l'oggetto (compensazione).
5. `NomeFile`: solo il nome (niente percorso), caratteri di controllo rimossi, massimo 200.

Lo stesso file (stesso SHA-256) già allegato alla bolletta → 409 "Documento già allegato".

### D5. Download

`GET /bollette/{id}/allegati/{allegatoId}/contenuto`: stream dal bucket con
`Content-Type` salvato, `Content-Disposition: inline; filename*=UTF-8''…`,
`X-Content-Type-Options: nosniff`, `Cache-Control: private, max-age=300`. Il client lo
scarica con `HttpClient` (serve l'header Authorization) come `Blob` e lo apre con un object
URL: immagini in un modale Ionic, PDF in una nuova scheda (o "Condividi" con
`@capacitor/share` quando non si può aprire).

### D6. Eliminazioni

- Allegato: riga eliminata, poi oggetto (best effort; un errore viene registrato nei log e
  l'oggetto resta orfano ma inaccessibile).
- Bolletta: il cascade elimina le righe; l'endpoint, letti prima i percorsi, elimina gli
  oggetti dopo il commit.
- Abitazione: dopo il commit `EliminaPrefissoAsync("abitazioni/{id}/")`.
- Pulizia periodica degli orfani: Non-Goal; un oggetto orfano non è raggiungibile da
  nessuna API.

### D7. Endpoint (prefisso `/api/v1/abitazioni/{abitazioneId}`)

| Metodo | Path | Request | Response |
|---|---|---|---|
| GET | `/bollette/{id}/allegati` | – | 200 `AllegatoDto[]` |
| POST | `/bollette/{id}/allegati` | multipart `file` | 201 `AllegatoDto`; 409 limite/duplicato; 413; 415 |
| GET | `/bollette/{id}/allegati/{allegatoId}/contenuto` | – | 200 stream |
| DELETE | `/bollette/{id}/allegati/{allegatoId}` | – | 204 |

```
AllegatoDto { id, nomeFile, tipoContenuto, dimensione, creatoDaNome, creatoIl }
```

`BollettaDto` riceve `numeroAllegati` (conteggio nella stessa query dell'elenco).

### D8. Frontend

- `bollette/allegati-bolletta.component`: elenco con icona per tipo, dimensione leggibile
  ("1,2 MB"), autore e data; pulsanti "Allega PDF" (`<input type="file"
  accept="application/pdf,image/*">`) e "Scatta foto" (`accept="image/*"
  capture="environment"`); eliminazione con conferma. Mostrato nel modale di una bolletta
  già salvata; per una nuova bolletta il pulsante compare dopo il primo salvataggio
  ("Salva e allega").
- `shared/comprimi-immagine.ts`: immagini oltre 1,5 MB o oltre 2000 px sul lato lungo
  → ridimensionate a 2000 px e convertite in JPEG qualità 0,8 con `createImageBitmap` +
  `OffscreenCanvas`/`canvas`, rispettando l'orientamento EXIF
  (`imageOrientation: 'from-image'`). I PDF non sono toccati. Controllo lato client di
  tipo e dimensione per un errore immediato, ripetuto comunque dal server.
- Progresso del caricamento con `reportProgress` di `HttpClient`.
- Icona `attach-outline` con numero nell'elenco bollette quando `numeroAllegati > 0`.

## Risks / Trade-offs

- [Piano Blaze sul progetto Firebase] → resta il budget alert esistente (1 €) da estendere
  al progetto Firebase; l'uso previsto (qualche centinaio di MB) costa centesimi al mese.
- [Bucket in EU senza fascia gratuita] → scelta consapevole per tenere i dati in Europa
  come il database; costo trascurabile.
- [Upload attraverso Cloud Run consuma banda e tempo di istanza] → file piccoli dopo la
  compressione; il limite di 10 MB è lontano dai 32 MB di Cloud Run.
- [File malevoli] → solo 4 tipi verificati dai magic byte, `nosniff`, nessuna esecuzione
  lato server; i PDF si aprono nel visualizzatore del dispositivo.
- [Oggetti orfani dopo errori] → inaccessibili; eventuale pulizia futura.

## Migration Plan

1. Infrastruttura (documentata in `docs/allegati-bollette.md`): piano Blaze sul progetto
   Firebase, bucket predefinito in `europe-west1` (o multi-regione EU), regole "deny all",
   ruolo `storage.objectAdmin` sul bucket al service account di runtime, budget alert sul
   progetto Firebase.
2. Migration `AddAllegatiBollette`. Additiva.
3. Deploy backend con `Archivio__Bucket` in `backend.yml`, poi PWA; deploy delle regole
   Storage insieme a Hosting (`firebase.json` → `storage.rules`).
4. Rollback: revisione Cloud Run precedente; i file restano nel bucket e tornano visibili
   con la nuova versione.
