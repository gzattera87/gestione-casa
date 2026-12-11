import { type Page, expect, test } from '@playwright/test';

/*
 * Scheda Bollette end-to-end, con sessione Firebase finta nello storage e backend simulato
 * (profilo "Pixel 7").
 */

const API_KEY = 'AIzaSyBXuqao8OPyDpRVQmqB0n9e43j-YcdDfNg';
const API = 'http://localhost:5236';
const ANNO = new Date().getFullYear();

const utenteFirebase = {
  uid: 'uid-e2e-bollette',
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

function bolletta(id: number, anno: number) {
  return {
    id,
    utenzaId: 10,
    utenzaNome: 'Luce casa',
    utenzaTipo: 'Luce',
    unitaMisura: 'kWh',
    numeroDocumento: null,
    dataEmissione: null,
    periodoDal: `${anno}-01-01`,
    periodoAl: `${anno}-02-28`,
    consumo: null,
    importo: 100 + id,
    dataScadenza: `${anno}-03-20`,
    dataPagamento: `${anno}-03-18`,
    movimentoId: id,
    modalitaPagamentoId: 1,
    modalitaPagamentoNome: 'Conto corrente',
    costoUnitario: null,
    stato: 'Pagata',
    aCredito: false,
    creatoDaUtenteId: 1,
    creatoDaNome: 'Utente E2E',
    note: null,
    avvisi: [],
    creatoIl: `${anno}-01-01T00:00:00Z`,
    modificatoIl: `${anno}-01-01T00:00:00Z`,
  };
}

async function prepara(page: Page): Promise<string[]> {
  await page.addInitScript(({ chiave, utente }) => localStorage.setItem(chiave, JSON.stringify(utente)), {
    chiave: `firebase:authUser:${API_KEY}:[DEFAULT]`,
    utente: utenteFirebase,
  });
  await page.route(/googleapis\.com/, (route) => route.abort());

  const chiamate: string[] = [];
  await page.route(`${API}/**`, async (route) => {
    const url = new URL(route.request().url());
    chiamate.push(url.pathname + url.search);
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
      case '/api/v1/abitazioni/1/bollette': {
        const anno = url.searchParams.get('anno');
        const tutte = [bolletta(1, ANNO), bolletta(2, ANNO - 1)];
        return route.fulfill({ json: anno ? tutte.filter((b) => b.periodoDal.startsWith(anno)) : tutte });
      }
      case '/api/v1/abitazioni/1/utenze':
      case '/api/v1/abitazioni/1/modalita-pagamento':
      case '/api/v1/abitazioni/1/categorie':
        return route.fulfill({ json: [] });
      default:
        return route.fulfill({ status: 404, json: { title: 'Non trovato' } });
    }
  });
  return chiamate;
}

test("la scheda Bollette si apre sull'anno corrente", async ({ page }) => {
  const chiamate = await prepara(page);
  await page.goto('/tabs/bollette');

  const anno = page.locator('app-bollette .filtri ion-select').nth(1);
  await expect(anno).toHaveJSProperty('value', ANNO);
  await expect(anno.locator('.select-text')).toHaveText(String(ANNO));
  await expect(page.locator('app-bollette ion-item-sliding')).toHaveCount(1);
  expect(chiamate).toContain(`/api/v1/abitazioni/1/bollette?anno=${ANNO}`);
  expect(chiamate).not.toContain('/api/v1/abitazioni/1/bollette');
});

test('scegliendo "Tutti gli anni" compaiono anche le bollette degli anni precedenti', async ({ page }) => {
  const chiamate = await prepara(page);
  await page.goto('/tabs/bollette');
  await expect(page.locator('app-bollette ion-item-sliding')).toHaveCount(1);

  await page.locator('app-bollette .filtri ion-select').nth(1).click();
  await page.locator('ion-popover ion-radio').filter({ hasText: 'Tutti gli anni' }).click();

  await expect(page.locator('app-bollette ion-item-sliding')).toHaveCount(2);
  expect(chiamate).toContain('/api/v1/abitazioni/1/bollette');
});
