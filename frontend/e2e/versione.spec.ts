import { type Page, expect, test } from '@playwright/test';

/*
 * Versioni in Impostazioni: sessione Firebase finta e backend simulato, con /health che dichiara
 * la versione delle API (docs/versioning.md).
 */

const API_KEY = 'AIzaSyBXuqao8OPyDpRVQmqB0n9e43j-YcdDfNg';
const API = 'http://localhost:5236';

const utenteFirebase = {
  uid: 'uid-e2e-versione',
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

async function apriImpostazioni(page: Page, versione: string): Promise<void> {
  await page.addInitScript(({ chiave, utente }) => localStorage.setItem(chiave, JSON.stringify(utente)), {
    chiave: `firebase:authUser:${API_KEY}:[DEFAULT]`,
    utente: utenteFirebase,
  });
  await page.route(/googleapis\.com/, (route) => route.abort());
  await page.route(`${API}/**`, async (route) => {
    const percorso = new URL(route.request().url()).pathname;
    if (percorso === '/health') {
      return route.fulfill({ json: { status: 'ok', ambiente: 'produzione', versione } });
    }
    if (percorso === '/api/v1/me') {
      return route.fulfill({
        json: {
          id: 1,
          email: utenteFirebase.email,
          nomeVisualizzato: utenteFirebase.displayName,
          abitazioni: [{ id: 7, nome: 'Casa Milano', ruolo: 'Amministratore' }],
        },
      });
    }
    return route.fulfill({ status: 404, json: { title: 'Non trovato' } });
  });
  await page.goto('/tabs/impostazioni');
}

test('Impostazioni mostra la versione dell app e delle API', async ({ page }) => {
  await apriImpostazioni(page, '999.0.0+44.def5678');

  await expect(page.locator('ion-item.versione-app ion-note')).toHaveText(/^\d+\.\d+\.\d+\+dev$/);
  await expect(page.locator('ion-item.versione-api ion-note')).toHaveText('999.0.0+44.def5678');
  await expect(page.locator('ion-item.versioni-diverse')).toContainText('App e API hanno versioni diverse');
});
