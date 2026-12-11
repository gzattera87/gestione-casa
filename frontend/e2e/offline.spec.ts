import { type Page, type Route, expect, test } from '@playwright/test';

/*
 * Uso offline: due uscite registrate senza rete, ricarica dell'app offline con dati e coda ancora
 * presenti, ritorno online con invio automatico e nessun doppione anche se una risposta va persa.
 * Sessione Firebase finta e backend simulato (con l'idempotenza su chiaveClient del server vero).
 *
 * In sviluppo il service worker non c'è: la ricarica "offline" serve la shell dal dev server ma
 * con navigator.onLine = false e le API irraggiungibili, come farebbe la PWA installata.
 */

const API_KEY = 'AIzaSyBXuqao8OPyDpRVQmqB0n9e43j-YcdDfNg';
const API = 'http://localhost:5236';
const OGGI = new Date();
const MESE = { anno: OGGI.getFullYear(), mese: OGGI.getMonth() + 1 };

const utenteFirebase = {
  uid: 'uid-e2e-offline',
  email: 'e2e@example.com',
  emailVerified: true,
  displayName: 'Utente E2E',
  isAnonymous: false,
  providerData: [],
  stsTokenManager: {
    refreshToken: 'refresh-finto',
    accessToken: 'token-finto',
    expirationTime: Date.now() + 24 * 3600 * 1000,
  },
  createdAt: '0',
  lastLoginAt: '0',
  apiKey: API_KEY,
  appName: '[DEFAULT]',
};

const CATEGORIE = [{ id: 1, nome: 'Spesa alimentare' }].map((c) => ({
  tipo: 'Uscita',
  icona: 'cart',
  colore: null,
  ordine: c.id,
  diSistema: false,
  attiva: true,
  modalitaPagamentoId: null,
  modalitaPagamentoNome: null,
  soglie: [],
  importoNascosto: false,
  ...c,
}));

const MODALITA = [
  {
    id: 1,
    nome: 'Contanti',
    tipo: 'Contanti',
    titolareUtenteId: null,
    titolareNome: null,
    contoId: null,
    contoNome: null,
    intestatarioUnicoContoId: null,
    utilizzabilePerEntrate: true,
    icona: null,
    ordine: 1,
    predefinita: true,
    attiva: true,
  },
];

interface Backend {
  /** POST /movimenti ricevuti, in ordine (anche quelli la cui risposta è andata persa). */
  post: { chiaveClient: string; importo: number }[];
  /** Movimenti registrati, uno per chiave. */
  registrati: Map<string, Record<string, unknown>>;
  /** API irraggiungibili (ricarica "offline"). */
  irraggiungibile: boolean;
  /** Chiavi per cui il server registra ma la risposta non arriva al telefono. */
  rispostaPersa: Set<string>;
}

async function prepara(page: Page): Promise<Backend> {
  await page.addInitScript(
    ({ chiave, utente }) => {
      localStorage.setItem(chiave, JSON.stringify(utente));
      if (sessionStorage.getItem('e2e-offline')) {
        Object.defineProperty(Navigator.prototype, 'onLine', { configurable: true, get: () => false });
      }
    },
    { chiave: `firebase:authUser:${API_KEY}:[DEFAULT]`, utente: utenteFirebase },
  );
  await page.route(/googleapis\.com/, (route) => route.abort());

  const backend: Backend = { post: [], registrati: new Map(), irraggiungibile: false, rispostaPersa: new Set() };
  await page.route(`${API}/**`, (route) => rispondi(route, backend));
  return backend;
}

function rispondi(route: Route, backend: Backend) {
  const richiesta = route.request();
  const url = new URL(richiesta.url());
  if (url.pathname === '/health') {
    return route.fulfill({ json: { status: 'ok', ambiente: 'produzione', versione: '1.0.0+dev' } });
  }
  if (backend.irraggiungibile) {
    return route.abort('internetdisconnected');
  }
  if (richiesta.method() === 'POST' && url.pathname === '/api/v1/abitazioni/1/movimenti') {
    const body = richiesta.postDataJSON() as { chiaveClient: string; importo: number };
    backend.post.push({ chiaveClient: body.chiaveClient, importo: body.importo });
    // Idempotenza come nel backend: stessa chiave → 200 con il movimento già registrato.
    const esistente = backend.registrati.get(body.chiaveClient);
    if (esistente) {
      return route.fulfill({ status: 200, json: esistente });
    }
    const movimento = {
      id: 100 + backend.registrati.size,
      ...body,
      categoriaNome: 'Spesa alimentare',
      modalitaNome: 'Contanti',
      modalitaDestinazioneNome: null,
      creatoDaUtenteId: 1,
      creatoDaNome: 'Utente E2E',
      creatoIl: '',
      modificatoIl: '',
      avvisiSoglia: [],
    };
    backend.registrati.set(body.chiaveClient, movimento);
    if (backend.rispostaPersa.delete(body.chiaveClient)) {
      return route.abort('connectionreset');
    }
    return route.fulfill({ status: 201, json: movimento });
  }
  switch (url.pathname) {
    case '/api/v1/me':
      return route.fulfill({
        json: {
          id: 1,
          email: utenteFirebase.email,
          nomeVisualizzato: utenteFirebase.displayName,
          abitazioni: [{ id: 1, nome: 'Casa E2E', ruolo: 'Amministratore' }],
        },
      });
    case '/api/v1/abitazioni/1/movimenti': {
      const movimenti = [...backend.registrati.values()];
      const uscite = movimenti.reduce((s, m) => s + (m['importo'] as number), 0);
      return route.fulfill({
        json: { ...MESE, movimenti, totaleEntrate: 0, totaleUscite: uscite, saldo: -uscite },
      });
    }
    case '/api/v1/abitazioni/1/categorie':
      return route.fulfill({ json: CATEGORIE });
    case '/api/v1/abitazioni/1/modalita-pagamento':
      return route.fulfill({ json: MODALITA });
    case '/api/v1/abitazioni/1/ricorrenze/esegui':
      return route.fulfill({ json: { movimentiCreati: 0, ricorrenze: [] } });
    default:
      return route.fulfill({ status: 404, json: { title: 'Non trovato' } });
  }
}

async function registraUscita(page: Page, importo: string): Promise<void> {
  await page.getByRole('button', { name: 'Nuovo movimento' }).click();
  const modale = page.locator('app-movimento-modale');
  await modale.locator('ion-input.importo input').fill(importo);
  await modale.locator('ion-select[formcontrolname="categoriaId"]').click();
  await page.locator('ion-action-sheet button').filter({ hasText: 'Spesa alimentare' }).click();
  await modale.getByRole('button', { name: 'Salva' }).click();
  await expect(modale).toBeHidden();
}

const pagina = (page: Page) => page.locator('app-movimenti');
const inCoda = (page: Page) => pagina(page).locator('ion-list.da-sincronizzare ion-item');
const chipCoda = (page: Page) => pagina(page).locator('app-stato-offline ion-chip.da-sincronizzare');
const chipOffline = (page: Page) => pagina(page).locator('app-stato-offline ion-chip.offline');

test('uscite offline: restano dopo la ricarica e al ritorno online si inviano una volta sola', async ({
  page,
  context,
}) => {
  const backend = await prepara(page);

  // Primo uso online: anagrafiche e mese finiscono nella cache del dispositivo.
  await page.goto('/tabs/movimenti');
  await expect(pagina(page).locator('.vuoto')).toContainText('Nessun movimento');
  await expect(chipOffline(page)).toBeHidden();

  // Al supermercato senza rete: due uscite in coda.
  await context.setOffline(true);
  await expect(chipOffline(page)).toBeVisible();
  await registraUscita(page, '45,30');
  await expect(page.locator('ion-toast').last()).toHaveJSProperty(
    'message',
    'Salvato sul dispositivo, verrà inviato appena possibile',
  );
  await registraUscita(page, '12');
  await expect(inCoda(page)).toHaveCount(2);
  await expect(chipCoda(page)).toHaveText('2 da sincronizzare');
  await expect(pagina(page).locator('.nota-totali')).toHaveText('esclusi 2 movimenti non sincronizzati');
  expect(backend.post).toEqual([]);

  // L'app si riapre ancora senza rete: dati salvati e coda ci sono ancora.
  backend.irraggiungibile = true;
  await page.evaluate(() => sessionStorage.setItem('e2e-offline', '1'));
  await context.setOffline(false);
  await page.reload();
  await expect(pagina(page).locator('.banner-cache')).toContainText('Offline · dati del');
  await expect(inCoda(page)).toHaveCount(2);
  await expect(chipOffline(page)).toBeVisible();
  await expect(chipCoda(page)).toHaveText('2 da sincronizzare');
  expect(backend.post).toEqual([]);

  // Torna la rete; la risposta al primo invio va persa: il nuovo tentativo non lo duplica.
  const [primo] = await page.evaluate(async () => {
    const db = await new Promise<IDBDatabase>((ok, ko) => {
      const r = indexedDB.open('casa-offline-uid-e2e-offline');
      r.onsuccess = () => ok(r.result);
      r.onerror = () => ko(r.error);
    });
    const tutte = await new Promise<{ chiaveClient: string }[]>((ok) => {
      const r = db.transaction('coda').objectStore('coda').index('creatoIl').getAll();
      r.onsuccess = () => ok(r.result as { chiaveClient: string }[]);
    });
    db.close();
    return tutte.map((o) => o.chiaveClient);
  });
  backend.rispostaPersa.add(primo);
  backend.irraggiungibile = false;
  await page.evaluate(() => {
    sessionStorage.removeItem('e2e-offline');
    Object.defineProperty(Navigator.prototype, 'onLine', { configurable: true, get: () => true });
    window.dispatchEvent(new Event('online'));
  });

  // Primo tentativo perso, nuovo tentativo dopo 5 s: entrambi registrati, una volta sola.
  await expect(inCoda(page)).toHaveCount(0, { timeout: 15_000 });
  await expect(chipCoda(page)).toBeHidden();
  expect(backend.registrati.size).toBe(2);
  const chiavi = backend.post.map((p) => p.chiaveClient);
  expect(chiavi.filter((c) => c === primo)).toHaveLength(2);
  expect(new Set(chiavi).size).toBe(2);
  expect(backend.post.map((p) => p.importo).sort()).toEqual([12, 45.3, 45.3]);

  // Elenco e totali aggiornati dal server.
  await expect(pagina(page).locator('.banner-cache')).toBeHidden();
  await expect(pagina(page).locator('ion-list:not(.da-sincronizzare) ion-item')).toHaveCount(2);
  await page.screenshot({ path: 'test-results/offline-sincronizzato.png' });
});
