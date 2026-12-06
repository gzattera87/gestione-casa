## Decisions

### Enum TipoMovimento esteso
`Entrata = 1, Uscita = 2, Giroconto = 3`. Le categorie accettano solo 1 o 2
(vincolo CHECK su `Categoria.Tipo IN (1,2)`).

### Un'unica tabella Movimento
Il giroconto è un movimento con `ModalitaDestinazioneId` valorizzata e `CategoriaId`
nulla. Un'unica tabella semplifica elenco, ricerca e saldi; le regole sono
garantite da vincoli CHECK.

| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AbitazioneId | int | FK → Abitazione, NOT NULL, ON DELETE CASCADE |
| Tipo | smallint | NOT NULL, CHECK IN (1,2,3) |
| Data | date | NOT NULL |
| Importo | numeric(12,2) | NOT NULL, CHECK > 0 |
| CategoriaId | int | FK → Categoria, NULL |
| ModalitaPagamentoId | int | FK → ModalitaPagamento, NOT NULL (origine per giroconto) |
| ModalitaDestinazioneId | int | FK → ModalitaPagamento, NULL |
| CreatoDaUtenteId | int | FK → Utente, NOT NULL |
| Descrizione | varchar(200) | NULL |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

CHECK di coerenza:
```
(Tipo IN (1,2) AND CategoriaId IS NOT NULL AND ModalitaDestinazioneId IS NULL)
OR
(Tipo = 3 AND CategoriaId IS NULL AND ModalitaDestinazioneId IS NOT NULL
 AND ModalitaDestinazioneId <> ModalitaPagamentoId)
```
FK verso le anagrafiche **composite** (AbitazioneId, CategoriaId) → Categoria(AbitazioneId, Id),
idem per le due modalità: un movimento non può mai puntare a un'altra abitazione,
nemmeno per errore nel codice. `ON DELETE NO ACTION` (le anagrafiche si disattivano,
non si cancellano; NO ACTION, e non RESTRICT, permette la cancellazione a cascata
dell'intera abitazione).
`CreatoDaUtenteId` resta anche se l'utente lascia l'abitazione.

Indici: (AbitazioneId, Data DESC); (AbitazioneId, CategoriaId); (AbitazioneId, ModalitaPagamentoId);
indice trigram `pg_trgm` su Descrizione opzionale, da aggiungere solo se la ricerca rallenta.

### Calcolo saldi
Query aggregata unica (GROUP BY modalità con CASE sul tipo), nessun saldo
memorizzato: a questi volumi è immediata ed evita disallineamenti.

### Endpoint
| Metodo | Path | Note |
|---|---|---|
| GET | /api/v1/abitazioni/{abitazioneId}/movimenti?anno=&mese=&tipo=&categoriaId=&modalitaId=&creatoDa=&testo= | `{ movimenti[], totaleEntrate, totaleUscite, saldo }` |
| GET | /api/v1/abitazioni/{abitazioneId}/movimenti/{id} | |
| POST | /api/v1/abitazioni/{abitazioneId}/movimenti | 201 |
| PUT | /api/v1/abitazioni/{abitazioneId}/movimenti/{id} | |
| DELETE | /api/v1/abitazioni/{abitazioneId}/movimenti/{id} | 204 |
| GET | /api/v1/abitazioni/{abitazioneId}/modalita-pagamento/saldi | `[{ id, nome, saldo }] + totale` |

DTO movimento in risposta: include `categoriaNome`, `modalitaNome`,
`modalitaDestinazioneNome`, `creatoDaNome` per non costringere il client a join.

### Frontend
- Scheda Movimenti: selettore mese in alto (swipe sinistra/destra), card totali,
  `ion-list` raggruppata per giorno con `ion-item-sliding` (modifica/elimina).
- FAB "+" → modale con segment Uscita/Entrata/Giroconto; tastiera numerica
  (`inputmode="decimal"`), parsing con virgola decimale italiana.
- Formattazione con `CurrencyPipe` locale `it-IT`.
