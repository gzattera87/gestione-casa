import { type Page, expect, test } from '@playwright/test';

/*
 * Importi nascosti nell'elenco dei movimenti: l'entrata di una categoria con "Nascondi importo"
 * compare come "+ ••••", l'occhio la mostra solo per quella riga e, lasciando la scheda, torna
 * nascosta. Sessione Firebase finta e backend simulato.
 */

const API_KEY = 'AIzaSyBXuqao8OPyDpRVQmqB0n9e43j-YcdDfNg';
const API = 'http://localhost:5236';
const BASE = '/api/v1/abitazioni/1';
const OGGI = new Date();
const ISO_OGGI = `${OGGI.getFullYear()}-${String(OGGI.getMonth() + 1).padStart(2, '0')}-${String(OGGI.getDate()).padStart(2, '0')}`;

const utenteFirebase = {
  uid: 'uid-e2e-importo-nascosto',
  email: 'mario@example.com',
  emailVerified: true,
  displayName: 'Mario',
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

const categoria = (id: number, nome: string, tipo: 'Entrata' | 'Uscita', importoNascosto: boolean) => ({
  id,
  nome,
  tipo,
  icona: null,
  colore: null,
  ordine: id,
  diSistema: false,
  attiva: true,
  modalitaPagamentoId: null,
  modalitaPagamentoNome: null,
  fornitoreId: null,
  fornitoreNome: null,
  soglie: [],
  importoNascosto,
});
const CATEGORIE = [categoria(1, 'Stipendio', 'Entrata', true), categoria(3, 'Spesa alimentare', 'Uscita', false)];

const movimento = (id: number, tipo: 'Entrata' | 'Uscita', importo: number, cat: (typeof CATEGORIE)[number]) => ({
  id,
  tipo,
  data: ISO_OGGI,
  importo,
  categoriaId: cat.id,
  categoriaNome: cat.nome,
  modalitaPagamentoId: 1,
  modalitaNome: 'Conto corrente',
  modalitaDestinazioneId: null,
  modalitaDestinazioneNome: null,
  creatoDaUtenteId: 1,
  creatoDaNome: 'Mario',
  descrizione: null,
  creatoIl: '',
  modificatoIl: '',
  importoNascosto: cat.importoNascosto,
});

async function prepara(page: Page): Promise<void> {
  await page.addInitScript(({ chiave, utente }) => localStorage.setItem(chiave, JSON.stringify(utente)), {
    chiave: `firebase:authUser:${API_KEY}:[DEFAULT]`,
    utente: utenteFirebase,
  });
  await page.route(/googleapis\.com/, (route) => route.abort());

  await page.route(`${API}/**`, async (route) => {
    const url = new URL(route.request().url());
    switch (url.pathname) {
      case '/health':
        return route.fulfill({ json: { status: 'ok', ambiente: 'produzione', versione: '1.0.0+dev' } });
      case '/api/v1/me':
        return route.fulfill({
          json: {
            id: 1,
            email: utenteFirebase.email,
            nomeVisualizzato: 'Mario',
            abitazioni: [{ id: 1, nome: 'Casa Milano', ruolo: 'Amministratore' }],
          },
        });
      case `${BASE}/movimenti`:
        return route.fulfill({
          json: {
            anno: OGGI.getFullYear(),
            mese: OGGI.getMonth() + 1,
            movimenti: [movimento(20, 'Entrata', 2100, CATEGORIE[0]), movimento(21, 'Uscita', 45.3, CATEGORIE[1])],
            totaleEntrate: 2100,
            totaleUscite: 45.3,
            saldo: 2054.7,
          },
        });
      case `${BASE}/ricorrenze/esegui`:
        return route.fulfill({ json: { movimentiCreati: 0, bolletteCreate: 0, ricorrenze: [] } });
      case `${BASE}/categorie`:
        return route.fulfill({ json: CATEGORIE });
      case `${BASE}/modalita-pagamento`:
      case `${BASE}/fornitori`:
      case `${BASE}/bollette`:
      case `${BASE}/utenze`:
        return route.fulfill({ json: [] });
      case `${BASE}/ripartizione`:
        return route.fulfill({ json: { attiva: false, dal: null, quote: [] } });
      default:
        return route.fulfill({ status: 404, json: { title: 'Non trovato' } });
    }
  });
}

test("l'importo nascosto si mostra con l'occhio e torna nascosto cambiando scheda", async ({ page }) => {
  await prepara(page);
  await page.goto('/tabs/movimenti');

  const righe = page.locator('app-movimenti ion-item.movimento');
  const stipendio = righe.filter({ hasText: 'Stipendio' });
  const spesa = righe.filter({ hasText: 'Spesa alimentare' });
  await expect(stipendio.locator('ion-note.importo')).toHaveText('+ ••••');
  await expect(spesa.locator('ion-note.importo')).toContainText('45,30');
  await expect(spesa.locator('ion-button.mostra-importo')).toHaveCount(0);
  await expect(page.locator('app-movimenti .totali')).toContainText('2.100,00');

  await stipendio.getByRole('button', { name: 'Mostra importo', exact: true }).click();

  await expect(stipendio.locator('ion-note.importo')).toContainText('2.100,00');
  await expect(stipendio.getByRole('button', { name: 'Nascondi importo', exact: true })).toBeVisible();
  await expect(page.locator('app-movimento-modale')).toHaveCount(0);

  await page.getByRole('button', { name: 'La mia area' }).click();
  await page.getByRole('menuitem', { name: 'Bollette' }).click();
  await expect(page).toHaveURL(/\/tabs\/bollette/);
  await page.locator('ion-tab-button[tab="movimenti"]').click();

  await expect(stipendio.locator('ion-note.importo')).toHaveText('+ ••••');
  await expect(stipendio.getByRole('button', { name: 'Mostra importo', exact: true })).toBeVisible();
});
