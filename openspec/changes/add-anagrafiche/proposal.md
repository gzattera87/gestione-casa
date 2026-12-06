## Why

Prima di registrare movimenti servono le anagrafiche che li classificano:
la **categoria** (cosa: spesa alimentare, stipendio, utenze...) e la
**modalità di pagamento** (con cosa: conto bancario, carta, Satispay, contanti...).
Con la modalità di pagamento si può anche conoscere il saldo di ogni "contenitore"
di denaro.

## What Changes

- Nuova entità `Categoria` con tipo Entrata/Uscita, gestibile dall'utente.
- Nuova entità `ModalitaPagamento` con tipo (Conto, Carta, Contanti, Portafoglio
  digitale, Altro), saldo iniziale opzionale e modalità predefinita.
- Le anagrafiche appartengono all'abitazione e sono condivise da tutti i suoi membri.
- Dati iniziali creati alla creazione di ogni abitazione (categorie e modalità comuni).
- Titolare opzionale della modalità di pagamento (es. "Carta di Anna").
- Pagine di gestione in Impostazioni: elenco, crea, modifica, disattiva, riordina.

## Capabilities

### New Capabilities

- `categorie`: gestione delle categorie di entrata e uscita.
- `modalita-pagamento`: gestione delle modalità di pagamento e del loro saldo iniziale.

### Modified Capabilities

Nessuna. La creazione dei dati iniziali di un'abitazione è descritta nelle
capability `categorie` e `modalita-pagamento`; i requisiti di `abitazioni`
non cambiano: si implementa il punto di estensione `IDatiInizialiAbitazione`.

## Impact

- Tabelle `Categoria`, `ModalitaPagamento`; migration `AddAnagrafiche`.
- Endpoint `/api/v1/categorie`, `/api/v1/modalita-pagamento`.
- Frontend: sezione Impostazioni → Categorie, Modalità di pagamento.
