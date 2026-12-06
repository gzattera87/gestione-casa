## Decisions

### Enum
- `TipoUtenza`: Luce=1, Gas=2, Acqua=3, Internet=4, Telefono=5, Rifiuti=6, Condominio=7, Altro=99
- `UnitaMisura`: Nessuna=0, kWh=1, Smc=2, MetriCubi=3, Litri=4
- `StatoBolletta` è **calcolato** (non salvato) da `DataPagamento` e `DataScadenza`.

### Tabella Utenza
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AbitazioneId | int | FK → Abitazione, NOT NULL, ON DELETE CASCADE |
| Nome | varchar(60) | NOT NULL |
| Tipo | smallint | NOT NULL |
| Fornitore | varchar(80) | NULL |
| CodiceFornitura | varchar(40) | NULL (POD/PDR: attributo, non chiave) |
| UnitaMisura | smallint | NOT NULL default 0 |
| ModalitaPagamentoId | int | FK → ModalitaPagamento, NULL |
| Attiva | boolean | NOT NULL default true |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

Indici: UNIQUE (AbitazioneId, lower(Nome)).

### Tabella Bolletta
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AbitazioneId | int | FK → Abitazione, NOT NULL, ON DELETE CASCADE |
| UtenzaId | int | FK → Utenza, NOT NULL, NO ACTION |
| NumeroDocumento | varchar(40) | NULL |
| DataEmissione | date | NULL |
| PeriodoDal | date | NOT NULL |
| PeriodoAl | date | NOT NULL, CHECK >= PeriodoDal |
| Consumo | numeric(12,3) | NULL, CHECK >= 0 |
| Importo | numeric(12,2) | NOT NULL, CHECK <> 0 |
| DataScadenza | date | NOT NULL |
| DataPagamento | date | NULL |
| MovimentoId | int | FK → Movimento, NULL, UNIQUE |
| CreatoDaUtenteId | int | FK → Utente, NOT NULL |
| Note | varchar(500) | NULL |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

CHECK: `(DataPagamento IS NULL) = (MovimentoId IS NULL)`.
FK composite (AbitazioneId, UtenzaId) → Utenza(AbitazioneId, Id); indice UNIQUE (AbitazioneId, Id) su Utenza.
`Utenza.ModalitaPagamentoId` composita allo stesso modo.
Indici: (AbitazioneId, DataScadenza); (UtenzaId, PeriodoDal).

Nota: qui `Importo` ammette valori negativi (conguagli a credito), eccezione
consapevole alla convenzione "importi sempre positivi" valida per i movimenti;
il movimento generato usa il valore assoluto, tipo Entrata e la categoria di
sistema "Rimborsi utenze".

### Costo unitario e costo mensile
- Costo unitario = Importo / Consumo (4 decimali), calcolato nel DTO.
- Per la futura dashboard, il costo di una bolletta si ripartisce sui mesi del
  periodo in proporzione ai giorni (bolletta bimestrale → due mesi). Funzione
  di dominio `RipartizioneMensile(bolletta)` già testata in questa change.

### Endpoint
| Metodo | Path | Note |
|---|---|---|
| GET/POST/PUT/DELETE | /api/v1/abitazioni/{abitazioneId}/utenze[/{id}] | |
| GET | /api/v1/abitazioni/{abitazioneId}/bollette?utenzaId=&anno=&stato= | |
| GET | /api/v1/abitazioni/{abitazioneId}/bollette/{id} | include costoUnitario, stato, avvisi |
| POST | /api/v1/abitazioni/{abitazioneId}/bollette | 201, `avvisi[]` per sovrapposizione |
| PUT | /api/v1/abitazioni/{abitazioneId}/bollette/{id} | aggiorna movimento collegato se pagata |
| DELETE | /api/v1/abitazioni/{abitazioneId}/bollette/{id} | elimina anche il movimento collegato |
| POST | /api/v1/abitazioni/{abitazioneId}/bollette/{id}/pagamento | body `{ data, modalitaPagamentoId }` |
| DELETE | /api/v1/abitazioni/{abitazioneId}/bollette/{id}/pagamento | annulla pagamento |

Operazioni di pagamento in transazione esplicita (`BeginTransactionAsync`).

### Frontend
- Scheda Bollette: chip di stato colorati (danger scaduta, warning in scadenza,
  success pagata), azione "Paga" con modale data + modalità.
- Impostazioni → Utenze: lista con icona per tipo.
- Modulo bolletta: consumo con suffisso unità dell'utenza, costo unitario mostrato live.
