import { type CDPSession, type Page, expect, test } from '@playwright/test';

/*
 * Sblocco biometrico end-to-end, con l'autenticatore virtuale WebAuthn di Chromium
 * (profilo "Pixel 7", quindi dispositivo mobile). La sessione Firebase è un utente
 * finto messo nello storage prima dell'avvio; Google e il backend sono simulati.
 */

const API_KEY = 'AIzaSyBXuqao8OPyDpRVQmqB0n9e43j-YcdDfNg';
const API = 'http://localhost:5236';

const utenteFirebase = {
  uid: 'uid-e2e',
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

interface Contesto {
  cdp: CDPSession;
  authenticatorId: string;
  chiamateApi: string[];
}

async function prepara(page: Page): Promise<Contesto> {
  // Sessione Firebase: messa una sola volta, così un logout resta tale anche dopo un reload.
  await page.addInitScript(
    ({ chiave, utente }) => {
      if (!sessionStorage.getItem('e2e-seminato')) {
        sessionStorage.setItem('e2e-seminato', '1');
        localStorage.setItem(chiave, JSON.stringify(utente));
      }
    },
    { chiave: `firebase:authUser:${API_KEY}:[DEFAULT]`, utente: utenteFirebase },
  );

  // Google: rete assente. Firebase tiene l'utente salvato se il refresh fallisce per errore di rete.
  await page.route(/googleapis\.com/, (route) => route.abort());

  const chiamateApi: string[] = [];
  await page.route(`${API}/**`, async (route) => {
    const url = new URL(route.request().url());
    if (url.pathname === '/health') {
      return route.fulfill({ json: { status: 'ok', ambiente: 'produzione', versione: '1.0.0+dev' } });
    }
    chiamateApi.push(url.pathname);
    if (url.pathname === '/api/v1/me') {
      return route.fulfill({
        json: {
          id: 1,
          email: utenteFirebase.email,
          nomeVisualizzato: utenteFirebase.displayName,
          abitazioni: [{ id: 1, nome: 'Casa E2E', ruolo: 'Amministratore' }],
        },
      });
    }
    return route.fulfill({ status: 404, json: { title: 'Non trovato' } });
  });

  const cdp = await page.context().newCDPSession(page);
  await cdp.send('WebAuthn.enable');
  const { authenticatorId } = await cdp.send('WebAuthn.addVirtualAuthenticator', {
    options: {
      protocol: 'ctap2',
      transport: 'internal',
      hasResidentKey: true,
      hasUserVerification: true,
      isUserVerified: true,
      automaticPresenceSimulation: true,
    },
  });
  return { cdp, authenticatorId, chiamateApi };
}

const overlay = (page: Page) => page.getByRole('dialog', { name: 'Casa è bloccata' });
const interruttore = (page: Page) => page.locator('ion-toggle.sblocco-biometrico');

async function attivaSblocco(page: Page): Promise<void> {
  await page.goto('/tabs/impostazioni');
  await expect(interruttore(page)).toBeVisible();
  await interruttore(page).click();
  await expect(page.getByText('Sblocco con impronta / Face ID attivato.')).toBeVisible();
  await expect(interruttore(page)).toHaveJSProperty('checked', true);
}

test('attivazione e sblocco automatico al riavvio', async ({ page }) => {
  const { chiamateApi } = await prepara(page);
  await attivaSblocco(page);

  chiamateApi.length = 0;
  await page.reload();

  // L'overlay compare e la verifica automatica (UV simulata riuscita) lo toglie.
  await expect(page.locator('app-tabs, ion-tabs').first()).toBeVisible();
  await expect(overlay(page)).toBeHidden();
  await expect(interruttore(page)).toHaveJSProperty('checked', true);
  expect(chiamateApi).toContain('/api/v1/me');
});

test('verifica fallita: app bloccata, nessuna API, poi Riprova e Esci', async ({ page }) => {
  const { cdp, authenticatorId, chiamateApi } = await prepara(page);
  await attivaSblocco(page);

  await cdp.send('WebAuthn.setUserVerified', { authenticatorId, isUserVerified: false });
  chiamateApi.length = 0;
  await page.reload();

  await expect(overlay(page)).toBeVisible();
  await expect(page.getByRole('alert')).toContainText('Verifica non riuscita');
  await expect(overlay(page).getByRole('button', { name: 'Riprova' })).toBeVisible();
  expect(chiamateApi).toEqual([]);

  // Riprova con la biometria di nuovo riconosciuta: si entra.
  await cdp.send('WebAuthn.setUserVerified', { authenticatorId, isUserVerified: true });
  await overlay(page).getByRole('button', { name: 'Riprova' }).click();
  await expect(overlay(page)).toBeHidden();
  await expect.poll(() => chiamateApi).toContain('/api/v1/me');
});

test('Esci e accedi con Google: logout e sblocco disattivato', async ({ page }) => {
  const { cdp, authenticatorId } = await prepara(page);
  await attivaSblocco(page);

  await cdp.send('WebAuthn.setUserVerified', { authenticatorId, isUserVerified: false });
  await page.reload();
  await expect(overlay(page)).toBeVisible();

  await overlay(page).getByRole('button', { name: 'Esci e accedi con Google' }).click();

  await expect(page).toHaveURL(/\/login$/);
  await expect(overlay(page)).toBeHidden();
  expect(await page.evaluate(() => localStorage.getItem('CapacitorStorage.sbloccoBiometrico'))).toBeNull();
});
