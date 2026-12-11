## Why

Capita spesso di anticipare soldi a qualcuno o di farseli prestare (una cena pagata per un amico, un acquisto fatto per un parente) e oggi l'app non ha un posto dove segnarlo: il promemoria resta nella testa o su un foglio, e quando il debito viene saldato bisogna ricordarsi di registrare a mano il movimento corrispondente. Una sezione "Dare / Avere" tiene traccia di chi deve cosa e, al saldo, genera da sola il movimento di entrata o di uscita.

## What Changes

- Nuova sezione **Dare / Avere**: un elenco personale di voci, ognuna con tipo (**Debito** = devo io, **Credito** = mi devono), controparte (nome a testo libero), importo, data e descrizione opzionale.
- Le voci sono **personali**: ogni membro vede, crea, modifica ed elimina solo le proprie; gli altri membri dell'abitazione non le vedono.
- Elenco con filtro Aperte / Saldate / Tutte e totali delle voci aperte: totale che devo, totale che mi devono e saldo netto.
- Funzione **"Saldato"**: chiede data e modalità di pagamento e, nella stessa transazione, crea un movimento collegato alla voce, per l'importo intero:
  - Debito → movimento di **Uscita** nella categoria configurata per i debiti;
  - Credito → movimento di **Entrata** nella categoria configurata per i crediti.
- **Annulla saldo**: elimina il movimento collegato e la voce torna aperta. Il movimento collegato non si modifica né si elimina dalla scheda Movimenti (409), come per le bollette.
- Nuova impostazione dell'abitazione, modificabile dagli Amministratori: **categoria per i debiti saldati** (scelta tra le categorie di Uscita attive) e **categoria per i crediti incassati** (scelta tra le categorie di Entrata attive). Senza categoria configurata il saldo è rifiutato con un messaggio che invita a configurarla.
- Una categoria indicata nelle impostazioni dare/avere conta come "usata": se eliminata viene disattivata invece che cancellata.

## Capabilities

### New Capabilities
- `dare-avere`: voci personali di debito/credito verso terzi, elenco con totali, saldo che genera il movimento di entrata o uscita, annullamento del saldo, impostazione delle categorie usate per i movimenti generati, isolamento tra membri e tra abitazioni.

### Modified Capabilities
- `categorie`: la regola "Disattivazione invece di cancellazione" considera usata anche una categoria indicata nelle impostazioni dare/avere dell'abitazione.

## Impact

- **Database**: nuova tabella `VoceDareAvere`; due nuove colonne su `Abitazione` (`CategoriaDebitiId`, `CategoriaCreditiId`); migration EF Core.
- **Backend**: nuovo modulo `DareAvere` (endpoint CRUD, saldo, annullamento, impostazioni); `MovimentiEndpoints` rifiuta modifica/eliminazione dei movimenti collegati a una voce; `UsoAnagraficheMovimenti` considera le categorie delle impostazioni; il movimento generato rispetta le regole di `visibilita-entrate` e `ripartizione-spese`.
- **Frontend**: nuova pagina Dare/Avere (elenco, modale voce, modale saldo), nuova pagina impostazioni Dare/Avere nell'abitazione, indicazione nel dettaglio movimento quando è collegato a una voce.
- **API**: nuove rotte sotto `/api/v1/abitazioni/{abitazioneId}/dare-avere`.
- Nessuna modifica incompatibile per i client esistenti.
