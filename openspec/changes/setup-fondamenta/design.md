## Context

Più persone condividono le spese di una casa e una persona può gestire più case.
Hosting a costo zero: Cloud Run scala a zero, Neon sospende il calcolo dopo l'inattività.

## Goals / Non-Goals

**Goals**
- Struttura di progetto stabile, convenzioni dati applicate da subito.
- Modello multi-abitazione presente fin dalla prima migration.
- Auth senza gestire password. Deploy automatico a ogni push su `main`.

**Non-Goals**
- Inviti, gestione membri, creazione di altre abitazioni: change `add-condivisione-abitazione`.
- Funzionamento offline con sincronizzazione.

## Decisions

### Struttura repository
```
/backend
  Casa.sln
  src/Casa.Domain          entità, enum, regole di dominio (nessuna dipendenza)
  src/Casa.Infrastructure  DbContext, configurazioni EF, migrations
  src/Casa.Api             Minimal API, endpoint per feature, auth, DI
  tests/Casa.Tests         xUnit + WebApplicationFactory + Testcontainers
/frontend                  Ionic + Angular
/openspec
```
Endpoint raggruppati per feature, uso diretto del DbContext, niente CQRS/MediatR.

### Modello
```
Utente 1──* MembroAbitazione *──1 Abitazione 1──* (Categoria, ModalitaPagamento,
                                                    Movimento, Utenza, Bolletta)
```

#### Utente
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| FirebaseUid | varchar(128) | NOT NULL, UNIQUE |
| Email | varchar(256) | NOT NULL |
| NomeVisualizzato | varchar(100) | NULL |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

#### Abitazione
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| Nome | varchar(60) | NOT NULL |
| Indirizzo | varchar(200) | NULL |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

#### MembroAbitazione
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AbitazioneId | int | FK → Abitazione, NOT NULL, ON DELETE CASCADE |
| UtenteId | int | FK → Utente, NOT NULL |
| Ruolo | smallint | NOT NULL (Amministratore=1, Membro=2) |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

Indici: UNIQUE (AbitazioneId, UtenteId); (UtenteId).
Si usa un Id identity anche nella tabella ponte (coerenza con la convenzione),
con la coppia resa unica dall'indice.

### Abitazione corrente: rotta esplicita
Scelta: `/api/v1/abitazioni/{abitazioneId}/movimenti` invece di un header
(`X-Abitazione-Id`). Vantaggi: visibile nei log e in Swagger, testabile, nessuno
stato nascosto, cache HTTP per URL corrette.

Implementazione:
```csharp
var abitazione = app.MapGroup("/api/v1/abitazioni/{abitazioneId:int}")
    .RequireAuthorization()
    .AddEndpointFilter<MembroAbitazioneFilter>();
abitazione.MapGroup("/movimenti").MapMovimenti();
```
`MembroAbitazioneFilter` legge `abitazioneId`, verifica in `MembroAbitazione`
(con cache in memoria per (utenteId, abitazioneId), durata breve) e valorizza
`IAbitazioneCorrente { int Id; RuoloAbitazione Ruolo }`. Se non membro → 404.

### Isolamento dati
Le entità di dominio implementano `IDiAbitazione { int AbitazioneId }`.
Il DbContext riceve `IAbitazioneCorrente` e applica un **global query filter**
`e => e.AbitazioneId == abitazioneCorrente.Id`; in `SaveChanges` valorizza
`AbitazioneId` sulle entità nuove e rifiuta modifiche con AbitazioneId diverso.
I validatori verificano i riferimenti (CategoriaId, ecc.) tramite query già
filtrate: un Id di un'altra abitazione "non esiste" → 400.

Per evitare riferimenti incrociati anche a livello DB, le FK di dominio possono
essere **composite** (AbitazioneId, CategoriaId) → Categoria(AbitazioneId, Id),
con un indice UNIQUE (AbitazioneId, Id) sulle tabelle referenziate. Decisione:
adottarle per Movimento e Bolletta, dove il rischio è più alto.

### Provisioning utente
Middleware dopo l'autenticazione: legge il claim `user_id`, cerca `Utente` per
`FirebaseUid`; se assente, in un'unica transazione crea Utente, Abitazione "Casa mia",
MembroAbitazione (Amministratore) e i dati iniziali dell'abitazione
(`IDatiInizialiAbitazione`, completato dalle change successive).
Valorizza `IUtenteCorrente`. Cache per UID.

### Validazione JWT Firebase
```
Authority = https://securetoken.google.com/{projectId}
ValidIssuer = https://securetoken.google.com/{projectId}
ValidAudience = {projectId}
```

### Endpoint di questa change
| Metodo | Path | Note |
|---|---|---|
| GET | /health | anonimo |
| GET | /api/v1/me | utente + abitazioni con ruolo |

### Cold start
Prima richiesta 1–3 s (Cloud Run + Neon da zero). Mitigazioni: `PublishReadyToRun`,
immagine aspnet chiseled, endpoint Neon `-pooler`. L'app mostra uno skeleton loader.

### Frontend
- SDK `firebase` (modulare) per Auth, incapsulato in un `AuthService` con signal;
  `HttpInterceptor` funzionale per il Bearer token. Non si usa `@angular/fire`: al
  momento dello sviluppo non ha una versione stabile per Angular 22 e, per la sola
  Auth, aggiunge poco rispetto all'SDK. Persistenza della sessione: `browserLocalPersistence`.
- `AbitazioneCorrenteService` (signal) inizializzato da `/me` e da Capacitor
  Preferences; i servizi di feature costruiscono gli URL da `abitazioneId()`.
- Selettore nell'header (`ion-select` o popover) visibile su tutte le schede.
- Service worker: cache app shell, dati API in modalità `freshness`.

## Risks / Trade-offs

- Cloud Run richiede un account di fatturazione → budget alert a 1 €, `max-instances=2`.
- Cache di appartenenza: dopo la rimozione di un membro l'accesso può durare
  ancora per la durata della cache → TTL breve (60 s) e invalidazione esplicita.
