import { type Page, expect, test } from '@playwright/test';

/*
 * Barra in basso a quattro voci e menu "La mia area", su uno schermo da 360 px. Sessione Firebase
 * finta e backend simulato.
 */

const API_KEY = 'AIzaSyBXuqao8OPyDpRVQmqB0n9e43j-YcdDfNg';
const API = 'http://localhost:5236';

const utenteFirebase = {
  uid: 'uid-e2e-navigazione',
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

test.use({ viewport: { width: 360, height: 740 } });

async function prepara(page: Page): Promise<void> {
  await page.addInitScript(({ chiave, utente }) => localStorage.setItem(chiave, JSON.stringify(utente)), {
    chiave: `firebase:authUser:${API_KEY}:[DEFAULT]`,
    utente: utenteFirebase,
  });
  await page.route(/googleapis\.com/, (route) => route.abort());

  await page.route(`${API}/**`, async (route) => {
    switch (new URL(route.request().url()).pathname) {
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
      case '/api/v1/abitazioni/1/bollette':
      case '/api/v1/abitazioni/1/utenze':
        return route.fulfill({ json: [] });
      default:
        // Le sezioni restano vuote: qui conta solo la navigazione.
        return route.fulfill({ status: 404, json: { title: 'Non trovato' } });
    }
  });
}

const miaArea = (page: Page) => page.getByRole('button', { name: 'La mia area' });
const voce = (page: Page, nome: string) => page.getByRole('menuitem', { name: nome });

test.beforeEach(async ({ page }) => prepara(page));

test("trascinare oltre l'inizio non arriva al browser, che ricaricherebbe l'app", async ({ page }) => {
  await page.goto('/tabs/bollette');
  for (const elemento of ['html', 'body']) {
    await expect(page.locator(elemento)).toHaveCSS('overscroll-behavior-y', 'none');
  }
});

test('dal menu si apre la Dashboard e "La mia area" resta evidenziata', async ({ page }) => {
  await page.goto('/tabs/movimenti');
  await expect(miaArea(page)).not.toHaveClass(/tab-selected/);

  await miaArea(page).click();
  await expect(page.getByRole('menuitem')).toHaveText(['Impostazioni', 'Dashboard', 'Bollette']);
  await expect(page).toHaveURL(/\/tabs\/movimenti/);
  await expect(voce(page, 'Impostazioni')).toBeFocused();
  // Screenshot a menu aperto, finita l'animazione.
  await page.screenshot({ path: 'test-results/navigazione-menu.png', animations: 'disabled' });

  await voce(page, 'Dashboard').click();

  await expect(page).toHaveURL(/\/tabs\/dashboard/);
  await expect(page.getByRole('menuitem')).toHaveCount(0);
  await expect(miaArea(page)).toHaveClass(/tab-selected/);
  await expect(page.locator('ion-tab-button.tab-selected')).toHaveCount(0);
});

test('il tocco sullo sfondo nel punto del "+" chiude il menu senza inserire un movimento', async ({ page }) => {
  await page.goto('/tabs/movimenti');
  const piu = (await page.locator('app-movimenti ion-fab-button').boundingBox())!;

  await miaArea(page).click();
  await expect(voce(page, 'Bollette')).toBeVisible();
  await page.mouse.click(piu.x + piu.width / 2, piu.y + piu.height / 2);

  await expect(page.getByRole('menuitem')).toHaveCount(0);
  await expect(page).toHaveURL(/\/tabs\/movimenti/);
  await expect(page.locator('app-movimento-modale')).toHaveCount(0);
});

test('il menu si chiude col secondo tocco e con Escape', async ({ page }) => {
  await page.goto('/tabs/movimenti');

  await miaArea(page).click();
  await miaArea(page).click();
  await expect(page.getByRole('menuitem')).toHaveCount(0);

  await miaArea(page).click();
  await expect(voce(page, 'Bollette')).toBeVisible();
  // Il tasto Indietro di Android non si simula qui: si prova sul telefono.
  await page.keyboard.press('Escape');
  await expect(page.getByRole('menuitem')).toHaveCount(0);
  await expect(miaArea(page)).toBeFocused();
  await expect(page).toHaveURL(/\/tabs\/movimenti/);
});

for (const modalita of ['md', 'ios']) {
  test(`l'indirizzo diretto delle bollette evidenzia "La mia area" (${modalita})`, async ({ page }) => {
    await page.goto(`/tabs/bollette?ionic:mode=${modalita}`);

    await expect(page.locator('app-bollette')).toBeVisible();
    await expect(miaArea(page)).toHaveClass(/tab-selected/);
    const etichette = page.locator('ion-tab-bar ion-label');
    await expect(etichette).toHaveText(['Movimenti', 'Spesa', 'Dare/Avere', 'La mia area']);
    // Quattro voci della stessa larghezza.
    const larghezze = await page
      .locator('ion-tab-bar > ion-tab-button, ion-tab-bar > button')
      .evaluateAll((elementi) => elementi.map((e) => Math.round(e.getBoundingClientRect().width)));
    expect(larghezze).toEqual([90, 90, 90, 90]);
    const tagliate = await etichette.evaluateAll((elementi) =>
      elementi.filter((e) => e.scrollWidth > e.clientWidth).map((e) => e.textContent),
    );
    expect(tagliate).toEqual([]);
    // Senza i toast delle chiamate non simulate, che coprirebbero la barra.
    await page.screenshot({ path: `test-results/navigazione-${modalita}.png`, style: 'ion-toast { display: none }' });
  });
}
