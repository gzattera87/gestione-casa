## Decisions

### Tabella InvitoAbitazione
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AbitazioneId | int | FK → Abitazione, NOT NULL, ON DELETE CASCADE |
| Codice | varchar(32) | NOT NULL, UNIQUE |
| Ruolo | smallint | NOT NULL |
| CreatoDaUtenteId | int | FK → Utente, NOT NULL |
| ScadeIl | timestamptz | NOT NULL |
| UsatoDaUtenteId | int | FK → Utente, NULL |
| UsatoIl | timestamptz | NULL |
| RevocatoIl | timestamptz | NULL |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

`Codice` NON è una chiave: è un segreto (128 bit da `RandomNumberGenerator`,
Base64Url) che serve solo a trovare l'invito dal link. La PK resta `int` identity,
come da convenzione. Un Id numerico nel link sarebbe indovinabile, per questo serve il codice.

### Autorizzazione per ruolo
Policy `AmministratoreAbitazione` implementata come endpoint filter che legge
`IAbitazioneCorrente.Ruolo`; 403 se Membro. Regole "almeno un Amministratore"
verificate nel servizio in transazione con lock `SELECT ... FOR UPDATE` sui
membri dell'abitazione, per evitare che due Amministratori escano insieme.

### Eliminazione abitazione
Cancellazione fisica con `ON DELETE CASCADE` da Abitazione verso tutte le tabelle
di dominio. Le FK tra entità di dominio sono NO ACTION (non RESTRICT): il
controllo avviene a fine istruzione, quindi la cascata dall'abitazione elimina
movimenti, bollette e anagrafiche insieme senza errori di ordine.

### Endpoint
| Metodo | Path | Ruolo | Note |
|---|---|---|---|
| POST | /api/v1/abitazioni | autenticato | crea + dati iniziali |
| PUT | /api/v1/abitazioni/{abitazioneId} | Amministratore | nome, indirizzo |
| DELETE | /api/v1/abitazioni/{abitazioneId} | Amministratore | 204 |
| GET | /api/v1/abitazioni/{abitazioneId}/membri | membro | |
| PUT | /api/v1/abitazioni/{abitazioneId}/membri/{membroId} | Amministratore | ruolo |
| DELETE | /api/v1/abitazioni/{abitazioneId}/membri/{membroId} | Amministratore | rimozione |
| DELETE | /api/v1/abitazioni/{abitazioneId}/membri/me | membro | abbandona |
| GET | /api/v1/abitazioni/{abitazioneId}/inviti | Amministratore | inviti attivi |
| POST | /api/v1/abitazioni/{abitazioneId}/inviti | Amministratore | `{ ruolo }` → `{ link, scadeIl }` |
| DELETE | /api/v1/abitazioni/{abitazioneId}/inviti/{invitoId} | Amministratore | revoca |
| GET | /api/v1/inviti/{codice} | autenticato | anteprima: abitazione, invitante; 410 se non valido |
| POST | /api/v1/inviti/{codice}/accetta | autenticato | 200 `{ abitazioneId }` |

Le rotte `/api/v1/inviti/{codice}` stanno fuori dal gruppo abitazione: chi accetta
non è ancora membro. Rate limiting (`AddRateLimiter`, finestra fissa) su queste
rotte per scoraggiare tentativi sui codici.

### Frontend
- Impostazioni → Abitazioni: elenco con ruolo, "Nuova abitazione".
- Dettaglio abitazione: nome/indirizzo, Membri, Inviti attivi, "Invita"
  (Capacitor Share / Web Share API), "Abbandona", "Elimina" (solo Amministratore).
- Rotta `/invito/:codice` accessibile anche da non autenticati: salva il codice,
  manda al login, poi mostra l'anteprima e i pulsanti Accetta/Rifiuta.
- Firebase Hosting: rewrite di tutte le rotte su `index.html` per i deep link.
