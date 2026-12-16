import { type Page, expect, test } from '@playwright/test';

/*
 * Elenco con ricerca nei campi di anagrafica: uso da tastiera su computer, apertura al tocco e filtro
 * delle bollette. Sessione Firebase finta e backend simulato.
 */

const API_KEY = 'AIzaSyBXuqao8OPyDpRVQmqB0n9e43j-YcdDfNg';
const API = 'http://localhost:5236';
const utenteFirebase = {
  uid: 'uid-e2e-ricerca',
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

const voce = (id: number, nome: string) => ({ id, nome, attiva: true });

const RISPOSTE: Record<string, unknown> = {
  '/health': { status: 'ok', ambiente: 'produzione', versione: '1.0.0+dev' },
  '/api/v1/me': {
    id: 1,
    email: utenteFirebase.email,
    nomeVisualizzato: utenteFirebase.displayName,
    abitazioni: [{ id: 1, nome: 'Casa E2E', ruolo: 'Amministratore' }],
  },
  '/api/v1/abitazioni/1/movimenti': {
    anno: 2027,
    mese: 1,
    movimenti: [],
    totaleEntrate: 0,
    totaleUscite: 0,
    saldo: 0,
  },
  '/api/v1/abitazioni/1/categorie': ['Caffè e bar', 'Spesa alimentare'].map((nome, i) => ({
    ...voce(i + 1, nome),
    tipo: 'Uscita',
    ordine: i + 1,
    soglie: [],
  })),
  '/api/v1/abitazioni/1/modalita-pagamento': [],
  '/api/v1/abitazioni/1/fornitori': [voce(1, 'Conad'), voce(2, 'Enel'), voce(3, 'Esselunga')],
  '/api/v1/abitazioni/1/utenze': [{ ...voce(1, 'Luce casa'), tipo: 'Luce', unitaMisura: 'kWh' }],
  '/api/v1/abitazioni/1/bollette': [],
  '/api/v1/abitazioni/1/ricorrenze/esegui': { movimentiCreati: 0, ricorrenze: [] },
};

async function prepara(page: Page): Promise<void> {
  await page.addInitScript(({ chiave, utente }) => localStorage.setItem(chiave, JSON.stringify(utente)), {
    chiave: `firebase:authUser:${API_KEY}:[DEFAULT]`,
    utente: utenteFirebase,
  });
  await page.route(/googleapis\.com/, (route) => route.abort());
  await page.route(`${API}/**`, (route) => {
    const risposta = RISPOSTE[new URL(route.request().url()).pathname];
    return risposta
      ? route.fulfill({ json: risposta })
      : route.fulfill({ status: 404, json: { title: 'Non trovato' } });
  });
}

async function nuovoMovimento(page: Page) {
  await prepara(page);
  await page.goto('/tabs/movimenti');
  // Il mese mostrato dice che l'abitazione è nota: da qui il modale attende le anagrafiche.
  await expect(page.locator('app-movimenti .vuoto')).toContainText('Nessun movimento');
  await page.getByRole('button', { name: 'Nuovo movimento' }).click();
  return page.locator('app-movimento-modale');
}

test.describe('su computer', () => {
  test.use({ viewport: { width: 1280, height: 800 }, isMobile: false, hasTouch: false });

  test('il campo si apre da tastiera, si cerca senza accenti e si sceglie', async ({ page }) => {
    const modale = await nuovoMovimento(page);
    const elenco = page.locator('app-scelta-modale');
    const casella = elenco.locator('ion-searchbar input');
    const categoria = modale.locator('ion-select[formcontrolname="categoriaId"]');

    await categoria.locator('button').press('Enter');
    await expect(casella).toBeFocused();
    await page.keyboard.type('caffe');
    await expect(elenco.locator('ion-radio')).toHaveText(['Caffè e bar']);

    const radio = elenco.locator('ion-radio').first();
    await expect(async () => {
      await page.keyboard.press('Tab');
      await expect(radio).toBeFocused({ timeout: 500 });
    }).toPass({ timeout: 5000 });
    await page.keyboard.press('Space');

    await expect(elenco).toHaveCount(0);
    await expect(categoria.locator('.select-text')).toHaveText('Caffè e bar');

    await modale.locator('ion-select.fornitore button').press('Enter');
    await expect(casella).toBeFocused();
    await page.keyboard.type('idraulico');
    await expect(elenco.locator('.nessun-risultato')).toBeVisible();
    await expect(elenco.locator('ion-item.nuova')).toContainText('+ Nuovo…');
    await page.screenshot({ path: 'test-results/ricerca-nessun-risultato.png' });
  });
});

test('al tocco l’elenco si apre senza portare il fuoco sulla ricerca', async ({ page }) => {
  const modale = await nuovoMovimento(page);

  await modale.locator('ion-select.fornitore').click();

  const elenco = page.locator('app-scelta-modale');
  await expect(elenco.locator('ion-radio')).toHaveText(['Nessuno', 'Conad', 'Enel', 'Esselunga']);
  await expect(elenco.locator('ion-searchbar input')).not.toBeFocused();
  await expect(page.locator('ion-action-sheet, ion-popover, ion-alert')).toHaveCount(0);
  await page.screenshot({ path: 'test-results/ricerca-elenco.png' });
});

test('filtro utenza delle bollette: titolo dall’etichetta e niente «+ Nuovo…»', async ({ page }) => {
  await prepara(page);
  await page.goto('/tabs/bollette');

  const filtro = page.locator('app-bollette ion-select').first();
  await expect(filtro.locator('ion-select-option')).toHaveCount(2);
  await filtro.click();

  const elenco = page.locator('app-scelta-modale');
  await expect(elenco.locator('ion-title')).toHaveText('Utenza');
  await expect(elenco.locator('ion-radio')).toHaveText(['Tutte le utenze', 'Luce casa']);
  await expect(elenco.locator('ion-item.nuova')).toHaveCount(0);
});
