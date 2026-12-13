import { type Page, type Route, expect, test } from '@playwright/test';

/*
 * Lista della spesa su uno schermo da 360 px: tab bar a sei voci leggibile, spunta, PDF, WhatsApp e
 * consultazione senza rete. Sessione Firebase finta e backend simulato.
 */

const API_KEY = 'AIzaSyBXuqao8OPyDpRVQmqB0n9e43j-YcdDfNg';
const API = 'http://localhost:5236';
const BASE = '/api/v1/abitazioni/1/liste-spesa';

const utenteFirebase = {
  uid: 'uid-e2e-spesa',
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

const articolo = (id: number, nome: string, altro: Record<string, unknown> = {}) => ({
  id,
  nome,
  quantita: null,
  nota: null,
  acquistato: false,
  acquistatoIl: null,
  acquistatoDaNome: null as string | null,
  creatoDaNome: 'Utente E2E',
  ...altro,
});

interface Backend {
  articoli: ReturnType<typeof articolo>[];
}

function rispondi(route: Route, backend: Backend) {
  const richiesta = route.request();
  const { pathname } = new URL(richiesta.url());
  const spunta = /\/liste-spesa\/5\/articoli\/(\d+)\/acquistato$/.exec(pathname);
  if (spunta && richiesta.method() === 'PUT') {
    const trovato = backend.articoli.find((a) => a.id === Number(spunta[1]))!;
    trovato.acquistato = (richiesta.postDataJSON() as { acquistato: boolean }).acquistato;
    trovato.acquistatoDaNome = trovato.acquistato ? 'Utente E2E' : null;
    return route.fulfill({ json: trovato });
  }
  switch (pathname) {
    case '/health':
      return route.fulfill({ json: { status: 'ok', ambiente: 'produzione', versione: '1.0.0+dev' } });
    case '/api/v1/me':
      return route.fulfill({
        json: {
          id: 1,
          email: utenteFirebase.email,
          nomeVisualizzato: utenteFirebase.displayName,
          abitazioni: [{ id: 1, nome: 'Casa E2E', ruolo: 'Amministratore' }],
        },
      });
    case BASE: {
      const daAcquistare = backend.articoli.filter((a) => !a.acquistato).length;
      return route.fulfill({
        json: [{ id: 5, nome: 'Supermercato', daAcquistare, totale: backend.articoli.length }],
      });
    }
    case `${BASE}/5`: {
      const articoli = [...backend.articoli].sort((a, b) => Number(a.acquistato) - Number(b.acquistato));
      return route.fulfill({ json: { id: 5, nome: 'Supermercato', articoli } });
    }
    case '/api/v1/abitazioni/1/ricorrenze/esegui':
      return route.fulfill({ json: { movimentiCreati: 0, ricorrenze: [] } });
    default:
      return route.fulfill({ status: 404, json: { title: 'Non trovato' } });
  }
}

async function prepara(page: Page): Promise<void> {
  await page.addInitScript(({ chiave, utente }) => localStorage.setItem(chiave, JSON.stringify(utente)), {
    chiave: `firebase:authUser:${API_KEY}:[DEFAULT]`,
    utente: utenteFirebase,
  });
  await page.route(/googleapis\.com/, (route) => route.abort());
  const backend: Backend = {
    articoli: [articolo(1, 'Latte', { quantita: '2 l', nota: 'scremato' }), articolo(2, 'Uova')],
  };
  await page.route(`${API}/**`, (route) => rispondi(route, backend));
}

test.use({ viewport: { width: 360, height: 740 } });

test('lista della spesa a 360 px: tab, spunta, PDF, WhatsApp e offline', async ({ page, context }) => {
  await prepara(page);
  // Senza foglio di condivisione il PDF si scarica.
  await page.addInitScript(() => Object.defineProperty(Navigator.prototype, 'canShare', { value: undefined }));
  await page.goto('/tabs/spesa');

  // Sei schede, tutte intere: nessuna etichetta tagliata o fuori schermo.
  const etichette = page.locator('ion-tab-button ion-label');
  await expect(etichette).toHaveText(['Movimenti', 'Bollette', 'Spesa', 'Dare/Avere', 'Dashboard', 'Impostazioni']);
  await page.screenshot({ path: 'test-results/spesa-elenco-360.png' });
  const tagliate = await etichette.evaluateAll((elementi) =>
    elementi
      .filter((e) => {
        const { left, right } = e.getBoundingClientRect();
        return e.scrollWidth > e.clientWidth || left < 0 || right > window.innerWidth;
      })
      .map((e) => e.textContent?.trim()),
  );
  expect(tagliate).toEqual([]);

  const elenco = page.locator('app-liste-spesa');
  await expect(elenco.locator('ion-item.lista')).toContainText('2 da acquistare su 2');
  await elenco.locator('ion-item.lista').click();

  const lista = page.locator('app-lista-spesa');
  const righe = lista.locator('ion-item.articolo');
  await expect(righe).toHaveCount(2);

  // Spunta: l'articolo scende in fondo, barrato e con l'autore.
  await righe.first().locator('ion-checkbox').click();
  await expect(righe.last()).toHaveClass(/acquistato/);
  await expect(righe.last()).toContainText('acquistato da Utente E2E');
  await expect(righe.last().locator('ion-checkbox')).toHaveJSProperty('checked', true);
  await page.screenshot({ path: 'test-results/spesa-lista-360.png' });

  const menu = lista.getByRole('button', { name: 'Azioni della lista' });
  const azione = (testo: string) => page.locator('ion-action-sheet button').filter({ hasText: testo });

  await menu.click();
  const download = page.waitForEvent('download');
  await azione('Stampa PDF').click();
  const file = await download;
  expect(file.suggestedFilename()).toBe('Lista spesa - Supermercato.pdf');
  await file.saveAs('test-results/spesa.pdf');

  await expect(page.locator('ion-action-sheet')).toHaveCount(0);
  await context.route(/wa\.me/, (route) => route.fulfill({ body: 'ok' }));
  await menu.click();
  const finestra = context.waitForEvent('page');
  await azione('Condividi su WhatsApp').click();
  const whatsapp = await finestra;
  await whatsapp.waitForURL(/wa\.me/);
  expect(new URL(whatsapp.url()).searchParams.get('text')).toBe('🛒 Supermercato\n\n☐ Uova');
  await whatsapp.close();

  // Senza rete la spunta non cambia nulla, i dati restano quelli salvati.
  await context.setOffline(true);
  await righe.first().locator('ion-checkbox').click();
  await expect(page.locator('ion-toast').last()).toHaveJSProperty('message', 'Serve la connessione');
  await expect(righe.first().locator('ion-checkbox')).toHaveJSProperty('checked', false);
});
