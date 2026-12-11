# Versione dell'app

## Dove sta

La versione semantica `MAJOR.MINOR.PATCH` è scritta nel file [`VERSION`](../VERSION) nella radice
del repository, ed è la stessa per frontend e backend.

`frontend/package.json` ripete lo stesso numero. Se i due non coincidono, lo script
`frontend/scripts/genera-versione.mjs` si ferma con un errore, in locale e in CI.

## Rilasciare una nuova versione

Per esempio, per passare alla `1.1.0`, dalla radice del repository:

```bash
echo 1.1.0 > VERSION
cd frontend
npm version 1.1.0 --no-git-tag-version
npm run genera-versione
```

Il secondo comando aggiorna `package.json` e `package-lock.json`. Si fa il commit di questi tre file
e il merge su `main`: i workflow Frontend e Backend includono `VERSION` tra i percorsi che li fanno
partire, quindi pubblicano entrambi.

## Metadati di build

La versione completa è la versione semantica seguita da `+` e dai metadati di build:

| Build | Esempio |
|---|---|
| CI (GitHub Actions) | `1.0.0+45.abc1234`: numero di run del workflow e SHA breve del commit |
| Locale | `1.0.0+dev` |
| `docker build` senza argomenti | `0.0.0+dev` |

Frontend e backend sono pubblicati da due workflow distinti, quindi in produzione hanno di norma
numeri di run diversi (e anche commit diversi, se l'ultima modifica ha toccato una sola parte).

Per costruire in locale un'immagine del backend con la versione giusta:

```bash
docker build -t casa-api \
  --build-arg VERSIONE=$(cat VERSION) \
  --build-arg METADATI_VERSIONE=dev \
  ./backend
```

## Dove si vede

- Nell'app, in **Impostazioni → Informazioni**: versione dell'app e versione delle API.
- Nelle API, nel campo `versione` di `GET /health` (pubblico).

La versione delle API è quella letta all'avvio dell'app; se in quel momento il backend non rispondeva
compare "non disponibile" fino al riavvio dell'app.

## Avviso "App e API hanno versioni diverse"

Compare quando la parte `MAJOR.MINOR.PATCH` dell'app e delle API è diversa (i metadati dopo `+` non
contano). Di solito significa che:

- uno dei due deploy non è ancora terminato o è fallito: controllare le run in GitHub Actions;
- il telefono usa ancora la PWA in cache: chiudere e riaprire l'app.
