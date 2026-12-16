import { type Page, expect, test } from '@playwright/test';

import { scegliVoce } from './scelta';

/*
 * Nuovo movimento con soglie di spesa: modalità abituale della categoria proposta e avviso soglia
 * mostrato come toast dopo il salvataggio. Sessione Firebase finta e backend simulato.
 */

const API_KEY = 'AIzaSyBXuqao8OPyDpRVQmqB0n9e43j-YcdDfNg';
const API = 'http://localhost:5236';
const OGGI = new Date();

const utenteFirebase = {
  uid: 'uid-e2e-soglie',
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
  {
    id: 1,
    nome: 'Spesa alimentare',
    modalitaPagamentoId: 2,
    soglie: [{ id: 10, periodo: 'Mensile', importo: 300, percentualeAvviso: 80 }],
  },
  { id: 2, nome: 'Svago', modalitaPagamentoId: null, soglie: [] },
].map((c) => ({
  tipo: 'Uscita',
  icona: 'cart',
  colore: null,
  ordine: c.id,
  diSistema: false,
  attiva: true,
  modalitaPagamentoNome: c.modalitaPagamentoId ? 'Bancomat' : null,
  ...c,
}));

const MODALITA = [
  { id: 1, nome: 'Conto corrente', predefinita: true },
  { id: 2, nome: 'Bancomat', predefinita: false },
].map((m) => ({
  tipo: 'Conto',
  titolareUtenteId: null,
  titolareNome: null,
  contoId: null,
  contoNome: null,
  intestatarioUnicoContoId: null,
  utilizzabilePerEntrate: true,
  icona: null,
  ordine: m.id,
  attiva: true,
  ...m,
}));

async function prepara(page: Page): Promise<unknown[]> {
  await page.addInitScript(({ chiave, utente }) => localStorage.setItem(chiave, JSON.stringify(utente)), {
    chiave: `firebase:authUser:${API_KEY}:[DEFAULT]`,
    utente: utenteFirebase,
  });
  await page.route(/googleapis\.com/, (route) => route.abort());

  const inviati: unknown[] = [];
  await page.route(`${API}/**`, async (route) => {
    const richiesta = route.request();
    const url = new URL(richiesta.url());
    if (richiesta.method() === 'POST' && url.pathname === '/api/v1/abitazioni/1/movimenti') {
      const body = richiesta.postDataJSON();
      inviati.push(body);
      return route.fulfill({
        status: 201,
        json: {
          id: 50,
          ...body,
          categoriaNome: 'Spesa alimentare',
          modalitaNome: 'Bancomat',
          modalitaDestinazioneNome: null,
          creatoDaUtenteId: 1,
          creatoDaNome: 'Utente E2E',
          creatoIl: '',
          modificatoIl: '',
          avvisiSoglia: [
            {
              sogliaId: 10,
              categoriaId: 1,
              categoriaNome: 'Spesa alimentare',
              periodo: 'Mensile',
              inizioPeriodo: '',
              finePeriodo: '',
              importoSoglia: 300,
              percentualeAvviso: 80,
              speso: 250,
              percentualeRaggiunta: 83,
              superata: false,
            },
          ],
        },
      });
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
      case '/api/v1/abitazioni/1/movimenti':
        return route.fulfill({
          json: {
            anno: OGGI.getFullYear(),
            mese: OGGI.getMonth() + 1,
            movimenti: [],
            totaleEntrate: 0,
            totaleUscite: 0,
            saldo: 0,
          },
        });
      case '/api/v1/abitazioni/1/categorie':
        return route.fulfill({ json: CATEGORIE });
      case '/api/v1/abitazioni/1/modalita-pagamento':
        return route.fulfill({ json: MODALITA });
      default:
        return route.fulfill({ status: 404, json: { title: 'Non trovato' } });
    }
  });
  return inviati;
}

test("la categoria propone la sua modalità abituale e il salvataggio mostra l'avviso soglia", async ({ page }) => {
  const inviati = await prepara(page);
  await page.goto('/tabs/movimenti');

  // Il mese mostrato dice che l'abitazione è nota: da qui il modale attende le anagrafiche.
  await expect(page.locator('app-movimenti .vuoto')).toContainText('Nessun movimento');
  await page.getByRole('button', { name: 'Nuovo movimento' }).click();
  const modale = page.locator('app-movimento-modale');
  const modalita = modale.locator('ion-select.modalita-pagamento .select-text');
  await expect(modalita).toHaveText('Conto corrente');

  await modale.locator('ion-input.importo input').fill('50');
  await scegliVoce(page, modale.locator('ion-select[formcontrolname="categoriaId"]'), 'Spesa alimentare');
  await expect(modalita).toHaveText('Bancomat');

  await modale.getByRole('button', { name: 'Salva' }).click();

  const toast = page.locator('ion-toast.avvisi-soglia');
  await expect(toast).toHaveAttribute('color', 'warning');
  await expect(toast).toHaveJSProperty('message', 'Spesa alimentare: 250,00 € su 300,00 € questo mese (83%)');
  expect(inviati).toEqual([expect.objectContaining({ categoriaId: 1, modalitaPagamentoId: 2, importo: 50 })]);
  await page.screenshot({ path: 'test-results/soglie-toast.png' });
});
