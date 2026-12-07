## Decisions

### Tabelle vs enum
- `Categoria` e `ModalitaPagamento` sono **tabelle**: l'utente le crea e le modifica.
- `TipoMovimento` (Entrata=1, Uscita=2) e `TipoModalita` (Conto=1, Carta=2,
  Contanti=3, PortafoglioDigitale=4, Altro=99) sono **enum** salvati come `smallint`:
  sono fissi e il codice ci ragiona sopra (saldi, validazioni).
  Se servisse una UI per sceglierli, l'API espone `GET /api/v1/lookup/enum`
  con valori e descrizioni italiane.

### Tabella Categoria
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AbitazioneId | int | FK → Abitazione, NOT NULL, ON DELETE CASCADE |
| Nome | varchar(60) | NOT NULL |
| Tipo | smallint | NOT NULL (TipoMovimento) |
| Icona | varchar(40) | NULL (nome icona Ionicons) |
| Colore | char(7) | NULL (#RRGGBB) |
| Ordine | smallint | NOT NULL default 0 |
| DiSistema | boolean | NOT NULL default false |
| Attiva | boolean | NOT NULL default true |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

Indici: UNIQUE (AbitazioneId, Tipo, lower(Nome)).

### Tabella ModalitaPagamento
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AbitazioneId | int | FK → Abitazione, NOT NULL, ON DELETE CASCADE |
| Nome | varchar(60) | NOT NULL |
| Tipo | smallint | NOT NULL (TipoModalita) |
| TitolareUtenteId | int | FK → Utente, NULL (deve essere membro dell'abitazione) |
| ContoAddebitoId | int | FK → ModalitaPagamento, NULL |
| SaldoIniziale | numeric(12,2) | NOT NULL default 0 |
| DataSaldoIniziale | date | NULL |
| Icona | varchar(40) | NULL |
| Ordine | smallint | NOT NULL default 0 |
| Predefinita | boolean | NOT NULL default false |
| Attiva | boolean | NOT NULL default true |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

Indici: UNIQUE (AbitazioneId, lower(Nome));
UNIQUE parziale (AbitazioneId) WHERE Predefinita = true → una sola predefinita per abitazione, garantita dal DB.

Nota: SaldoIniziale può essere negativo (conto in rosso, carta con debito).

### Endpoint
| Metodo | Path | Note |
|---|---|---|
| GET | /api/v1/abitazioni/{abitazioneId}/categorie?tipo=&includiInattive= | ordinate per Ordine, Nome |
| GET | /api/v1/abitazioni/{abitazioneId}/categorie/{id} | |
| POST | /api/v1/abitazioni/{abitazioneId}/categorie | 201 + Location |
| PUT | /api/v1/abitazioni/{abitazioneId}/categorie/{id} | |
| DELETE | /api/v1/abitazioni/{abitazioneId}/categorie/{id} | 204; disattiva se usata |
| PUT | /api/v1/abitazioni/{abitazioneId}/categorie/ordine | body: `[{id, ordine}]` |
| GET/POST/PUT/DELETE | /api/v1/abitazioni/{abitazioneId}/modalita-pagamento[/{id}] | stessa forma |
| POST | /api/v1/abitazioni/{abitazioneId}/modalita-pagamento/{id}/predefinita | imposta predefinita in transazione |

### Seed dei dati iniziali
Implementazione di `IDatiInizialiAbitazione.Crea(abitazioneId)`, invocata nella
stessa transazione in cui nasce un'abitazione (provisioning di "Casa mia" e
creazione di nuove abitazioni). Non si usa `HasData` di EF perché i dati sono per abitazione.

### Unicità per FK composite
Indice UNIQUE (AbitazioneId, Id) su Categoria e ModalitaPagamento, richiesto dalle
FK composite di Movimento e Bolletta (vedi `setup-fondamenta`).

### Frontend
Impostazioni → "Categorie" (segment Entrate/Uscite, `ion-reorder` per l'ordine)
e "Modalità di pagamento" (lista con icona per tipo, stella sulla predefinita).
Modali di creazione/modifica con Reactive Forms.
