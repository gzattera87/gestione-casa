import { type Page, expect, test } from '@playwright/test';

/*
 * Notifiche push end-to-end: permesso concesso da Playwright, Firebase Cloud Messaging simulato
 * (window.__casaNotificheE2E, vedi src/app/core/notifiche-e2e.ts), sessione Firebase finta e
 * backend simulato. Si verificano le chiamate che l'app fa al backend.
 */

const API_KEY = 'AIzaSyBXuqao8OPyDpRVQmqB0n9e43j-YcdDfNg';
const API = 'http://localhost:5236';
const TOKEN = 'token-fcm-e2e';

const utenteFirebase = {
  uid: 'uid-e2e-notifiche',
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

interface Chiamata {
  metodo: string;
  percorso: string;
  body: unknown;
}

async function prepara(page: Page): Promise<Chiamata[]> {
  await page.context().grantPermissions(['notifications']);
  await page.addInitScript(
    ({ chiave, utente, token }) => {
      localStorage.setItem(chiave, JSON.stringify(utente));
      // Chromium headless risponde "denied" anche con il permesso concesso: si simula la risposta.
      Object.defineProperty(Notification, 'permission', { configurable: true, get: () => 'granted' });
      Notification.requestPermission = async () => 'granted';
      (window as unknown as { __casaNotificheE2E: { token: string } }).__casaNotificheE2E = { token };
    },
    { chiave: `firebase:authUser:${API_KEY}:[DEFAULT]`, utente: utenteFirebase, token: TOKEN },
  );
  await page.route(/googleapis\.com/, (route) => route.abort());

  const chiamate: Chiamata[] = [];
  let preferenze = { promemoriaBollette: true, giorniPreavviso: 3 };
  const dispositivi: unknown[] = [];

  await page.route(`${API}/**`, async (route) => {
    const richiesta = route.request();
    const percorso = new URL(richiesta.url()).pathname;
    const metodo = richiesta.method();
    if (percorso === '/health') {
      return route.fulfill({ json: { status: 'ok', ambiente: 'produzione', versione: '1.0.0+dev' } });
    }
    const body = richiesta.postData() ? (richiesta.postDataJSON() as unknown) : null;
    chiamate.push({ metodo, percorso, body });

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
    if (percorso === '/api/v1/me/dispositivi') {
      if (metodo === 'POST') {
        dispositivi.splice(0, dispositivi.length, {
          id: 1,
          piattaforma: 'Web',
          descrizione: 'Chrome su Android',
          ultimoUsoIl: '2027-01-10T08:00:00Z',
        });
        return route.fulfill({ status: 204 });
      }
      return route.fulfill({ json: dispositivi });
    }
    if (percorso === '/api/v1/me/dispositivi/rimozione') {
      dispositivi.length = 0;
      return route.fulfill({ status: 204 });
    }
    if (percorso === '/api/v1/me/dispositivi/prova') {
      return route.fulfill({ json: { inviati: 1, falliti: 0 } });
    }
    if (percorso === '/api/v1/abitazioni/7/notifiche/preferenze') {
      if (metodo === 'PUT') {
        preferenze = body as typeof preferenze;
      }
      return route.fulfill({ json: preferenze });
    }
    return route.fulfill({ status: 404, json: { title: 'Non trovato' } });
  });
  return chiamate;
}

const sezione = (page: Page) => page.locator('app-notifiche-impostazioni');
const di = (chiamate: Chiamata[], metodo: string, percorso: string): Chiamata[] =>
  chiamate.filter((c) => c.metodo === metodo && c.percorso === percorso);

test('attivazione: registra il token del dispositivo e mostra le notifiche attive', async ({ page }) => {
  const chiamate = await prepara(page);
  await page.goto('/tabs/impostazioni');

  await sezione(page).getByRole('button', { name: 'Attiva notifiche' }).click();

  await expect(sezione(page).locator('.stato-notifiche')).toContainText('Notifiche attive su questo dispositivo');
  expect(di(chiamate, 'POST', '/api/v1/me/dispositivi').map((c) => c.body)).toEqual([
    { token: TOKEN, piattaforma: 'Web', descrizione: 'Chrome su Android' },
  ]);
  await expect(page.locator('.dispositivi')).toContainText('Chrome su Android');

  // Notifica di prova e poi disattivazione.
  await sezione(page).getByRole('button', { name: 'Invia notifica di prova' }).click();
  await expect(page.getByText('Notifica di prova inviata.')).toBeVisible();
  await sezione(page).getByRole('button', { name: 'Disattiva' }).click();
  await expect(sezione(page).locator('.stato-notifiche')).toContainText('Notifiche disattivate');
  expect(di(chiamate, 'POST', '/api/v1/me/dispositivi/rimozione').map((c) => c.body)).toEqual([{ token: TOKEN }]);
});

test('preferenze: preavviso e promemoria dell abitazione corrente', async ({ page }) => {
  const chiamate = await prepara(page);
  await page.goto('/tabs/impostazioni');
  await expect(sezione(page).locator('ion-toggle.promemoria-bollette')).toContainText('Casa Milano');

  await sezione(page).locator('ion-select.preavviso').click();
  await page.locator('ion-popover ion-radio').filter({ hasText: '7 giorni prima' }).click();
  await expect.poll(() => di(chiamate, 'PUT', '/api/v1/abitazioni/7/notifiche/preferenze').length).toBe(1);

  await sezione(page).locator('ion-toggle.promemoria-bollette').click();
  await expect(sezione(page).locator('ion-select.preavviso')).toBeHidden();

  expect(di(chiamate, 'PUT', '/api/v1/abitazioni/7/notifiche/preferenze').map((c) => c.body)).toEqual([
    { promemoriaBollette: true, giorniPreavviso: 7 },
    { promemoriaBollette: false, giorniPreavviso: 7 },
  ]);
});

test('messaggio in primo piano: toast con "Apri" che porta alle bollette', async ({ page }) => {
  await prepara(page);
  await page.goto('/tabs/impostazioni');
  await sezione(page).getByRole('button', { name: 'Attiva notifiche' }).click();
  await expect(sezione(page).locator('.stato-notifiche')).toContainText('Notifiche attive su questo dispositivo');

  await page.evaluate(() =>
    (window as unknown as { __casaNotificheE2E: { ricevi: (m: unknown) => void } }).__casaNotificheE2E.ricevi({
      titolo: 'Bolletta in scadenza · Casa Milano',
      testo: 'Luce casa: 118,60 € entro mercoledì 20/01',
      url: '/tabs/bollette?abitazione=7',
    }),
  );

  const toast = page.locator('ion-toast').filter({ hasText: 'Luce casa' });
  await expect(toast).toContainText('Luce casa: 118,60 €');
  await toast.getByRole('button', { name: 'Apri' }).click();
  await expect(page).toHaveURL(/\/tabs\/bollette$/);
});
