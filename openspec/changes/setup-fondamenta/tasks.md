## 1. Infrastruttura e account

- [x] 1.1 Creare progetto Firebase (Auth con provider Google, Hosting)
- [x] 1.2 Collegare il progetto GCP, abilitare Cloud Run e Artifact Registry, budget alert 1 €
- [x] 1.3 Creare progetto Neon (regione EU), database `casa`, salvare connection string pooled
- [x] 1.4 Creare repository GitHub monorepo con `/backend`, `/frontend`, `/openspec`

## 2. Backend — base

- [x] 2.1 Creare soluzione e progetti Domain, Infrastructure, Api, Tests
- [x] 2.2 `CasaDbContext` con `UseIdentityByDefaultColumns`, colonne di audit automatiche
- [x] 2.3 Autenticazione JWT Bearer Firebase e policy di default "utente autenticato"
- [x] 2.4 ProblemDetails globale, CORS per Firebase Hosting e localhost
- [x] 2.5 Endpoint `GET /health`

## 3. Backend — utenti e abitazioni

- [x] 3.1 Entità `Utente`, `Abitazione`, `MembroAbitazione`, enum `RuoloAbitazione`
- [x] 3.2 Migration `Iniziale`
- [x] 3.3 Middleware di provisioning: Utente + "Casa mia" + membro Amministratore in transazione
- [x] 3.4 `IUtenteCorrente`, `IAbitazioneCorrente`, `MembroAbitazioneFilter` con cache
- [x] 3.5 Interfaccia `IDiAbitazione`, global query filter generico, controllo AbitazioneId in SaveChanges
- [x] 3.6 Punto di estensione `IDatiInizialiAbitazione` (vuoto per ora)
- [x] 3.7 Endpoint `GET /api/v1/me` con abitazioni e ruolo
- [x] 3.8 Dockerfile multi-stage con ReadyToRun

## 4. Frontend

- [x] 4.1 `ionic start` con Angular standalone, aggiungere `@angular/pwa`
- [x] 4.2 SDK `firebase` Auth (in `AuthService`), pagina Login con pulsante Google
- [x] 4.3 Guard sulle rotte protette, interceptor Bearer token
- [x] 4.4 `AbitazioneCorrenteService` con persistenza su Preferences
- [x] 4.5 Shell a schede con selettore abitazione nell'header; Impostazioni con "Esci"
- [x] 4.6 Manifest PWA: nome, icone, colori tema

## 5. Test

- [x] 5.1 401 senza token, 200 su /health
- [x] 5.2 Provisioning crea utente, abitazione e membro una sola volta
- [x] 5.3 Non membro su rotta di abitazione → 404
- [x] 5.4 Query filter: entità di un'altra abitazione non visibile
- [x] 5.5 `/me` restituisce più abitazioni con ruoli corretti

## 6. CI/CD

- [ ] 6.1 Workflow backend: build, test, push immagine, deploy Cloud Run (europe-west1, min-instances 0)
- [ ] 6.2 Applicazione migrations in pipeline (migration bundle)
- [ ] 6.3 Workflow frontend: build prod e deploy Firebase Hosting
