# Proposal

## Why

Per controllare una bolletta (letture, conguagli, contestazioni) o ritrovare un codice
cliente serve il documento originale, che oggi resta sparso tra e-mail, area clienti del
fornitore e carta. Allegare il PDF o una foto alla bolletta registrata in Casa tiene tutto
in un posto, condiviso tra i membri dell'abitazione.

## What Changes

- Ogni bolletta può avere **fino a 5 allegati**: PDF o immagini (JPEG, PNG, WebP), al
  massimo 10 MB ciascuno.
- Dal modulo della bolletta: "Allega PDF" (selettore file) e "Scatta foto" (fotocamera del
  telefono); le foto grandi vengono ridimensionate e compresse sul dispositivo prima
  dell'invio.
- Visualizzazione nell'app (anteprima immagine, PDF aperto nel visualizzatore del
  dispositivo), download, eliminazione. Nell'elenco bollette un'icona indica le bollette
  con allegati.
- I file sono salvati in **Firebase Storage** (bucket Cloud Storage del progetto Firebase).
  Il client non accede mai direttamente al bucket: carica e scarica tramite l'API, che
  verifica l'appartenenza all'abitazione. Le regole di sicurezza di Storage negano tutto ai
  client.
- Eliminando una bolletta o un'abitazione vengono eliminati anche i file.

## Capabilities

### New Capabilities
- `allegati-bollette`: caricamento, consultazione ed eliminazione dei documenti allegati
  alle bollette, con limiti di formato e dimensione e isolamento tra abitazioni.

### Modified Capabilities
<!-- Nessuna modifica ai requisiti esistenti di `bollette`: gli allegati sono una capability nuova. -->

## Impact

- **Infrastruttura**: il progetto Firebase passa al piano **Blaze** (requisito di Google
  per usare Cloud Storage for Firebase, anche nella fascia gratuita); bucket predefinito
  in regione EU; ruolo di scrittura sul bucket al service account di runtime di Cloud Run;
  regole Storage "deny all" in `frontend/storage.rules` deployate con Firebase CLI.
- **Backend**: entità `AllegatoBolletta`, migration EF Core; astrazione `IArchivioFile` con
  implementazione Google Cloud Storage (`Google.Cloud.Storage.V1`) e una in memoria per i
  test; endpoint multipart con verifica del tipo reale del file.
- **Frontend**: sezione Allegati nel modale bolletta, compressione immagini con canvas,
  visualizzatore, icona nell'elenco.
- **Test**: xUnit + Testcontainers (anche `fake-gcs-server` per l'implementazione GCS),
  Vitest per compressione e componenti.
