import { type Page, expect, test } from '@playwright/test';

/*
 * Impostazioni → Categorie end-to-end: soglie di spesa e modalità abituale, con sessione Firebase
 * finta e backend simulato (profilo "Pixel 7").
 */

const API_KEY = 'AIzaSyBXuqao8OPyDpRVQmqB0n9e43j-YcdDfNg';
const API = 'http://localhost:5236';

const utenteFirebase = {
  uid: 'uid-e2e-categorie',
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

function categoria(id: number, nome: string, tipo: 'Entrata' | 'Uscita', extra: object = {}) {
  return {
    id,
    nome,
    tipo,
    icona: 'cart',
    colore: '#EF6C00',
    ordine: id,
    diSistema: false,
    attiva: true,
    modalitaPagamentoId: null,
    modalitaPagamentoNome: null,
    soglie: [],
    importoNascosto: false,
    ...extra,
  };
}

const CATEGORIE = [
  categoria(1, 'Spesa alimentare', 'Uscita', {
    modalitaPagamentoId: 2,
    modalitaPagamentoNome: 'Bancomat',
    soglie: [
      { id: 10, periodo: 'Mensile', importo: 300, percentualeAvviso: 80 },
      { id: 11, periodo: 'Annuale', importo: 3000, percentualeAvviso: 90 },
    ],
  }),
  categoria(2, 'Svago', 'Uscita'),
  categoria(3, 'Stipendio', 'Entrata'),
];

const MODALITA = [
  { id: 1, nome: 'Conto corrente', tipo: 'Conto', predefinita: true, attiva: true },
  { id: 2, nome: 'Bancomat', tipo: 'Carta', predefinita: false, attiva: true },
].map((m) => ({
  titolareUtenteId: null,
  titolareNome: null,
  contoId: null,
  contoNome: null,
  intestatarioUnicoContoId: null,
  utilizzabilePerEntrate: true,
  icona: null,
  ordine: m.id,
  ...m,
}));

async function prepara(page: Page): Promise<{ metodo: string; percorso: string; body: unknown }[]> {
  await page.addInitScript(({ chiave, utente }) => localStorage.setItem(chiave, JSON.stringify(utente)), {
    chiave: `firebase:authUser:${API_KEY}:[DEFAULT]`,
    utente: utenteFirebase,
  });
  await page.route(/googleapis\.com/, (route) => route.abort());

  const scritture: { metodo: string; percorso: string; body: unknown }[] = [];
  await page.route(`${API}/**`, async (route) => {
    const richiesta = route.request();
    const url = new URL(richiesta.url());
    if (richiesta.method() !== 'GET') {
      scritture.push({ metodo: richiesta.method(), percorso: url.pathname, body: richiesta.postDataJSON() });
      return route.fulfill({ json: CATEGORIE[0] });
    }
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
      case '/api/v1/abitazioni/1/categorie':
        return route.fulfill({ json: CATEGORIE });
      case '/api/v1/abitazioni/1/modalita-pagamento':
        return route.fulfill({ json: MODALITA });
      case '/api/v1/abitazioni/1/fornitori':
        return route.fulfill({ json: [] });
      default:
        return route.fulfill({ status: 404, json: { title: 'Non trovato' } });
    }
  });
  return scritture;
}

test("l'elenco indica le categorie con soglie e il modulo le modifica", async ({ page }) => {
  const scritture = await prepara(page);
  await page.goto('/tabs/impostazioni/categorie');

  const spesa = page.locator('app-categorie ion-item').filter({ hasText: 'Spesa alimentare' });
  await expect(spesa.locator('p.soglie')).toHaveText(/2 soglie di spesa/);
  await expect(page.locator('app-categorie ion-item').filter({ hasText: 'Svago' }).locator('p.soglie')).toHaveCount(0);
  await page.locator('app-categorie ion-content').screenshot({ path: 'test-results/categorie-elenco.png' });

  await spesa.click();
  const modale = page.locator('app-categoria-modale');
  await expect(modale.locator('.soglia')).toHaveCount(2);
  await expect(modale.locator('ion-select.modalita-abituale .select-text')).toHaveText('Bancomat');

  await modale.locator('ion-item.aggiungi-soglia').click();
  await expect(modale.locator('.soglia')).toHaveCount(3);
  await modale.locator('.soglia').nth(2).locator('ion-input').first().locator('input').fill('50');
  await modale.screenshot({ path: 'test-results/categorie-modale-soglie.png' });

  await modale.getByRole('button', { name: 'Salva' }).click();
  await expect(modale).toHaveCount(0);
  expect(scritture).toHaveLength(1);
  expect(scritture[0]!.body).toMatchObject({
    modalitaPagamentoId: 2,
    soglie: [
      { id: 10, periodo: 'Mensile', importo: 300, percentualeAvviso: 80 },
      { id: 11, periodo: 'Annuale', importo: 3000, percentualeAvviso: 90 },
      { id: null, periodo: 'Mensile', importo: 50, percentualeAvviso: 80 },
    ],
  });
});

test('per una categoria di entrata il modulo non mostra le soglie', async ({ page }) => {
  await prepara(page);
  await page.goto('/tabs/impostazioni/categorie');

  await page.locator('app-categorie ion-segment-button[value="Entrata"]').click();
  await page.locator('app-categorie ion-item').filter({ hasText: 'Stipendio' }).click();

  const modale = page.locator('app-categoria-modale');
  await expect(modale.locator('ion-select.modalita-abituale')).toBeVisible();
  await expect(modale.locator('section.soglie')).toHaveCount(0);
});
