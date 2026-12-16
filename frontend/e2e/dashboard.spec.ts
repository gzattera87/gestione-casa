import { type Page, expect, test } from '@playwright/test';

/*
 * Scheda Dashboard end-to-end, con sessione Firebase finta nello storage e backend simulato
 * (profilo "Pixel 7"). I grafici sono disegnati davvero da Chart.js sul canvas.
 */

const API_KEY = 'AIzaSyBXuqao8OPyDpRVQmqB0n9e43j-YcdDfNg';
const API = 'http://localhost:5236';
const ANNO = new Date().getFullYear();

const utenteFirebase = {
  uid: 'uid-e2e-dashboard',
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

const CATEGORIE = [
  { id: 1, nome: 'Spesa alimentare', colore: '#EF6C00', icona: 'cart', importo: 420 },
  { id: 2, nome: 'Casa', colore: '#6D4C41', icona: 'home', importo: 650 },
  { id: 3, nome: 'Utenze', colore: '#F9A825', icona: 'flash', importo: 118.6 },
  { id: 4, nome: 'Trasporti', colore: '#1565C0', icona: 'car', importo: 95 },
];

function spese(anno: number, vuoto: boolean) {
  const mesi = Array.from({ length: 12 }, (_, i) => {
    const fattore = vuoto ? 0 : 0.8 + ((i * 7) % 5) / 10;
    const categorie = CATEGORIE.map((c) => ({
      categoriaId: c.id,
      importo: Math.round(c.importo * fattore * 100) / 100,
    }));
    return {
      mese: i + 1,
      totale: categorie.reduce((s, c) => s + c.importo, 0),
      totaleAnnoPrecedente: vuoto ? 0 : 1200 + i * 10,
      categorie: vuoto ? [] : categorie,
    };
  });
  const totale = mesi.reduce((s, m) => s + m.totale, 0);
  return {
    anno,
    mesi,
    totale,
    totaleAnnoPrecedente: mesi.reduce((s, m) => s + m.totaleAnnoPrecedente, 0),
    categorie: vuoto
      ? []
      : CATEGORIE.map((c) => ({
          id: c.id,
          nome: c.nome,
          colore: c.colore,
          icona: c.icona,
          attiva: true,
          totale: c.importo * 12,
        })),
    membri: vuoto
      ? []
      : [
          { utenteId: 1, nome: 'Utente E2E', membroAttuale: true, totale: totale * 0.6 },
          { utenteId: 2, nome: 'Anna', membroAttuale: true, totale: totale * 0.4 },
        ],
  };
}

function entrate(anno: number, vuoto: boolean) {
  const mesi = Array.from({ length: 12 }, (_, i) => ({
    mese: i + 1,
    totale: vuoto ? 0 : 2250,
    totaleAnnoPrecedente: vuoto ? 0 : 2000,
    categorie: vuoto ? [] : [{ categoriaId: 7, importo: 2250 }],
  }));
  return {
    anno,
    mesi,
    totale: mesi.reduce((s, m) => s + m.totale, 0),
    totaleAnnoPrecedente: mesi.reduce((s, m) => s + m.totaleAnnoPrecedente, 0),
    categorie: vuoto
      ? []
      : [{ id: 7, nome: 'Stipendio', colore: '#2E7D32', icona: 'briefcase', attiva: true, totale: 27000 }],
  };
}

/** Mesi di una categoria di utenza, ricavati dalle quote delle sue utenze. */
function categoria(id: number | null, nome: string, mesi: { totale: number }[]) {
  const conPrecedente = mesi.map((m, i) => ({
    mese: i + 1,
    totale: m.totale,
    totaleAnnoPrecedente: m.totale === 0 ? 0 : m.totale + 5,
  }));
  const totale = conPrecedente.reduce((s, m) => s + m.totale, 0);
  return {
    id,
    nome,
    totale,
    totaleAnnoPrecedente: conPrecedente.reduce((s, m) => s + m.totaleAnnoPrecedente, 0),
    conguagli: totale === 0 ? 0 : 40,
    conguagliAnnoPrecedente: 0,
    mesi: conPrecedente,
  };
}

function utenze(anno: number, vuoto: boolean) {
  const mesi = Array.from({ length: 12 }, (_, i) => {
    const luce = vuoto ? 0 : 55 + (i % 3) * 4;
    const gas = vuoto ? 0 : i < 3 || i > 9 ? 120 : 25;
    return {
      mese: i + 1,
      totale: luce + gas,
      totaleAnnoPrecedente: vuoto ? 0 : luce + gas + 10,
      utenze: vuoto
        ? []
        : [
            { utenzaId: 10, importo: luce },
            { utenzaId: 11, importo: gas },
          ],
    };
  });
  return {
    anno,
    mesi,
    totale: mesi.reduce((s, m) => s + m.totale, 0),
    totaleAnnoPrecedente: mesi.reduce((s, m) => s + m.totaleAnnoPrecedente, 0),
    utenze: vuoto
      ? []
      : [
          { id: 10, nome: 'Luce casa', tipo: 'Luce', attiva: true, totale: 700, categoriaUtenzaId: 1 },
          { id: 11, nome: 'Gas', tipo: 'Gas', attiva: true, totale: 760, categoriaUtenzaId: null },
        ],
    categorie: vuoto
      ? []
      : [
          categoria(
            1,
            'Spesa energetica',
            mesi.map((m) => ({ totale: m.utenze[0]!.importo })),
          ),
          categoria(
            null,
            'Senza categoria',
            mesi.map((m) => ({ totale: m.utenze[1]!.importo })),
          ),
        ],
  };
}

function costi(vuoto: boolean) {
  const punto = (dal: string, al: string, costo: number) => ({
    bollettaId: 1,
    periodoDal: dal,
    periodoAl: al,
    consumo: 100,
    importo: costo * 100,
    costoUnitario: costo,
  });
  return {
    dal: `${ANNO - 2}-01`,
    al: `${ANNO}-12`,
    serie: vuoto
      ? []
      : [
          {
            utenzaId: 10,
            nome: 'Luce casa',
            tipo: 'Luce',
            unitaMisura: 'kWh',
            categoriaUtenzaId: 1,
            punti: [
              punto(`${ANNO - 1}-01-01`, `${ANNO - 1}-02-28`, 0.31),
              punto(`${ANNO - 1}-03-01`, `${ANNO - 1}-04-30`, 0.29),
              punto(`${ANNO - 1}-05-01`, `${ANNO - 1}-06-30`, 0.2824),
            ],
          },
          {
            utenzaId: 11,
            nome: 'Gas',
            tipo: 'Gas',
            unitaMisura: 'Smc',
            punti: [
              punto(`${ANNO - 1}-01-01`, `${ANNO - 1}-02-28`, 1.2),
              punto(`${ANNO - 1}-11-01`, `${ANNO - 1}-12-31`, 1.1),
            ],
          },
        ],
  };
}

async function prepara(page: Page, { vuoto = false } = {}): Promise<string[]> {
  await page.addInitScript(({ chiave, utente }) => localStorage.setItem(chiave, JSON.stringify(utente)), {
    chiave: `firebase:authUser:${API_KEY}:[DEFAULT]`,
    utente: utenteFirebase,
  });
  await page.route(/googleapis\.com/, (route) => route.abort());

  const chiamate: string[] = [];
  await page.route(`${API}/**`, async (route) => {
    const url = new URL(route.request().url());
    chiamate.push(url.pathname + url.search);
    const anno = Number(url.searchParams.get('anno') ?? ANNO);
    switch (url.pathname) {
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
      case '/api/v1/abitazioni/1/dashboard/spese':
        return route.fulfill({ json: spese(anno, vuoto) });
      case '/api/v1/abitazioni/1/dashboard/entrate':
        return route.fulfill({ json: entrate(anno, vuoto) });
      case '/api/v1/abitazioni/1/dashboard/utenze':
        return route.fulfill({ json: utenze(anno, vuoto) });
      case '/api/v1/abitazioni/1/dashboard/costi-unitari':
        return route.fulfill({ json: costi(vuoto) });
      default:
        return route.fulfill({ status: 404, json: { title: 'Non trovato' } });
    }
  });
  return chiamate;
}

test('apertura: riepilogo, grafici disegnati e spesa per membro', async ({ page }) => {
  await prepara(page);
  await page.goto('/tabs/dashboard');

  await expect(page.locator('ion-title.anno')).toHaveText(String(ANNO));
  await expect(page.getByText(`Uscite ${ANNO}`)).toBeVisible();
  await expect(page.getByText(`rispetto al ${ANNO - 1}`).first()).toBeVisible();
  await expect(page.locator('.sezione-spese canvas')).toBeVisible();
  await expect(page.getByText(`Entrate ${ANNO}`)).toBeVisible();
  await expect(page.locator('.variazione-entrate')).toContainText('+12,5%');
  await expect(page.locator('.sezione-entrate canvas')).toBeVisible();
  await expect(page.locator('.sezione-utenze canvas')).toBeVisible();
  await expect(page.locator('.sezione-costi canvas')).toHaveCount(2);
  await expect(page.locator('.sezione-membri ion-item.membro')).toHaveCount(2);

  // Chart.js ha disegnato: il canvas ha dimensioni e la tabella accessibile i valori.
  const box = await page.locator('.sezione-spese canvas').boundingBox();
  expect(box!.height).toBeGreaterThan(150);
  await expect(page.locator('.sezione-costi app-tabella-dati').first()).toContainText('0,2824 €/kWh');
});

test('cambio anno: ricarica l anno prima, senza andare oltre l anno corrente', async ({ page }) => {
  const chiamate = await prepara(page);
  await page.goto('/tabs/dashboard');
  await expect(page.locator('.sezione-spese canvas')).toBeVisible();
  await expect(page.locator('ion-button.anno-successivo')).toHaveAttribute('disabled', '');

  await page.locator('ion-button.anno-precedente').click();

  await expect(page.locator('ion-title.anno')).toHaveText(String(ANNO - 1));
  await expect(page.getByText(`Uscite ${ANNO - 1}`)).toBeVisible();
  expect(chiamate).toContain(`/api/v1/abitazioni/1/dashboard/spese?anno=${ANNO - 1}`);
  expect(chiamate).toContain(`/api/v1/abitazioni/1/dashboard/entrate?anno=${ANNO - 1}`);
  expect(chiamate).toContain(`/api/v1/abitazioni/1/dashboard/utenze?anno=${ANNO - 1}`);
});

test('utenze per categoria: riepilogo e filtro su grafico mensile e costo unitario', async ({ page }) => {
  await prepara(page);
  await page.goto('/tabs/dashboard');

  const sezione = page.locator('.sezione-categorie');
  await expect(sezione.locator('ion-item.categoria')).toHaveCount(2);
  await expect(sezione.locator('ion-item.categoria').first()).toContainText('Spesa energetica');
  await expect(sezione.locator('ion-item.categoria').first()).toContainText('di cui conguagli');
  await expect(page.locator('.sezione-costi canvas')).toHaveCount(2);

  await sezione.locator('ion-select.filtro-categoria').click();
  await page.locator('ion-popover ion-item', { hasText: 'Spesa energetica' }).click();

  // Resta solo la Luce: un grafico del costo unitario e nessun Gas nel mensile.
  await expect(page.locator('.sezione-costi canvas')).toHaveCount(1);
  const mensile = page.locator('.sezione-utenze app-tabella-dati');
  await expect(mensile).toContainText('Luce casa');
  await expect(mensile).not.toContainText('Gas');
});

test('stato vuoto: invito a registrare movimenti e bollette', async ({ page }) => {
  await prepara(page, { vuoto: true });
  await page.goto('/tabs/dashboard');

  await expect(page.getByText('Registra movimenti e bollette per vedere quanto costa la casa.')).toBeVisible();
  await expect(page.locator('canvas')).toHaveCount(0);
});

test('a 360 px i grafici restano nella larghezza dello schermo', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 780 });
  await prepara(page);
  await page.goto('/tabs/dashboard');
  await expect(page.locator('.sezione-spese canvas')).toBeVisible();

  for (const canvas of await page.locator('canvas').all()) {
    await canvas.scrollIntoViewIfNeeded();
    const box = await canvas.boundingBox();
    expect(box!.x).toBeGreaterThanOrEqual(0);
    expect(box!.x + box!.width).toBeLessThanOrEqual(360);
  }

  // Istantanee da controllare a vista per le etichette sovrapposte (tick dei mesi a una lettera).
  await page.locator('.riepilogo').screenshot({ path: 'test-results/dashboard-360-riepilogo.png' });
  await page.locator('.sezione-spese').screenshot({ path: 'test-results/dashboard-360-spese.png' });
  await page.locator('.sezione-costi').screenshot({ path: 'test-results/dashboard-360-costi.png' });
});
