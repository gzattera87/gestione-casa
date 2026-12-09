# Proposal

## Why

Registrare molte spese una per una dal modulo è lento quando si recuperano settimane di
scontrini, o quando si riporta nell'app un foglio di calcolo già tenuto a mano. Poter
scaricare un modello Excel dall'app, compilarlo con calma e ricaricarlo permette di
inserire decine di movimenti in un colpo solo, con gli stessi controlli del modulo.

## What Changes

- **Modello Excel scaricabile**: l'app genera un file `.xlsx` dell'abitazione con le colonne
  Data, Tipo (Entrata/Uscita), Importo, Categoria, Modalità di pagamento, Fornitore
  (facoltativo), Descrizione (facoltativa). Categorie, modalità e fornitori attivi sono
  proposti come menu a tendina nelle celle; un foglio di istruzioni spiega il formato.
- **Caricamento in due passi**: caricato il file compilato, il sistema restituisce
  un'anteprima riga per riga con gli errori (data non valida, categoria sconosciuta o di
  tipo sbagliato, importo non valido...) e i possibili duplicati. Nulla viene registrato
  finché l'utente non conferma.
- **Conferma tutto-o-niente**: si può confermare solo se non ci sono righe in errore;
  l'utente corregge il file e lo ricarica. I possibili duplicati (stessa data, importo,
  modalità e categoria di un movimento esistente) sono segnalati e deselezionati, ma
  l'utente può includerli.
- I movimenti importati sono movimenti normali (autore = chi importa, nessuna ripartizione).
- Limiti: solo `.xlsx`, fino a 1 MB e 500 righe per file. Giroconti, ripartizione della
  spesa e pagamento di bollette restano fuori (si registrano dal modulo).
- Relazione con `add-import-csv`: quella change importa estratti conto bancari con profili
  e regole; questa importa un modello compilato a mano. Sono indipendenti e non condividono
  codice obbligatoriamente.

## Capabilities

### New Capabilities
- `import-excel`: scarico del modello Excel dell'abitazione, anteprima con validazione e
  conferma dell'importazione di entrate e uscite.

### Modified Capabilities
<!-- Nessuna: i movimenti importati sono movimenti normali con le regole esistenti. -->

## Impact

- **Backend**: modulo `Casa.Api/Importazioni/` con `GET /importazioni/modello`,
  `POST /importazioni/anteprima` e `POST /importazioni/conferma`; riuso delle regole di
  `MovimentoRichiestaValidator`. Dipendenza `ClosedXML` (lettura/scrittura `.xlsx`, MIT).
  Nessuna migration.
- **Frontend**: voce "Importa da Excel" nella scheda Movimenti, pagina a 3 passi
  (modello, caricamento, anteprima/esito); download del modello via `HttpClient` con il
  token di autenticazione.
- **Test**: xUnit + Testcontainers con file `.xlsx` di esempio generati nei test; test del
  componente Angular.
