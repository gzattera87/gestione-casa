import { type Page, expect, test } from '@playwright/test';

/*
 * Movimenti ricorrenti: creazione con anteprima delle prossime date e registrazione automatica
 * dei movimenti dovuti all'apertura della scheda Movimenti. Sessione Firebase finta e backend simulato.
 */

const API_KEY = 'AIzaSyBXuqao8OPyDpRVQmqB0n9e43j-YcdDfNg';
const API = 'http://localhost:5236';
const OGGI = new Date();
const BASE = '/api/v1/abitazioni/1';

const utenteFirebase = {
  uid: 'uid-e2e-ricorrenze',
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

const CATEGORIE = [{ id: 3, nome: 'Casa' }].map((c) => ({
  tipo: 'Uscita',
  icona: 'home',
  colore: null,
  ordine: c.id,
  diSistema: false,
  attiva: true,
  modalitaPagamentoId: null,
  modalitaPagamentoNome: null,
  soglie: [],
  importoNascosto: false,
  ...c,
}));

const MODALITA = [{ id: 1, nome: 'Conto corrente', predefinita: true }].map((m) => ({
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

const isoOggi = (giorno: number) =>
  `${OGGI.getFullYear()}-${String(OGGI.getMonth() + 1).padStart(2, '0')}-${String(giorno).padStart(2, '0')}`;

const AFFITTO_GENERATO = {
  id: 90,
  tipo: 'Uscita',
  data: isoOggi(1),
  importo: 750,
  categoriaId: 3,
  categoriaNome: 'Casa',
  modalitaPagamentoId: 1,
  modalitaNome: 'Conto corrente',
  modalitaDestinazioneId: null,
  modalitaDestinazioneNome: null,
  creatoDaUtenteId: 1,
  creatoDaNome: 'Utente E2E',
  descrizione: null,
  creatoIl: '',
  modificatoIl: '',
  movimentoRicorrenteId: 4,
  ricorrenzaNome: 'Affitto',
};

interface Stato {
  ricorrenze: unknown[];
  inviate: Record<string, unknown>[];
  esecuzioni: number;
  generati: boolean;
}

async function prepara(page: Page, movimentiCreati = 0): Promise<Stato> {
  await page.addInitScript(({ chiave, utente }) => localStorage.setItem(chiave, JSON.stringify(utente)), {
    chiave: `firebase:authUser:${API_KEY}:[DEFAULT]`,
    utente: utenteFirebase,
  });
  await page.route(/googleapis\.com/, (route) => route.abort());

  const stato: Stato = { ricorrenze: [], inviate: [], esecuzioni: 0, generati: false };
  await page.route(`${API}/**`, async (route) => {
    const richiesta = route.request();
    const url = new URL(richiesta.url());
    const metodo = richiesta.method();

    if (metodo === 'POST' && url.pathname === `${BASE}/ricorrenze/esegui`) {
      stato.esecuzioni++;
      stato.generati = movimentiCreati > 0;
      return route.fulfill({
        json: {
          movimentiCreati,
          ricorrenze: movimentiCreati > 0 ? [{ id: 4, nome: 'Affitto', creati: movimentiCreati, avvisi: [] }] : [],
        },
      });
    }
    if (metodo === 'POST' && url.pathname === `${BASE}/ricorrenze`) {
      const body = richiesta.postDataJSON() as Record<string, unknown>;
      stato.inviate.push(body);
      const creata = {
        id: 4,
        ...body,
        categoriaNome: 'Casa',
        modalitaNome: 'Conto corrente',
        modalitaDestinazioneNome: null,
        attiva: true,
        conclusa: false,
        prossimaData: body['dataInizio'],
        prossimeDate: [body['dataInizio']],
        occorrenzeGenerate: 0,
        arretrati: 0,
      };
      stato.ricorrenze.push(creata);
      return route.fulfill({ status: 201, json: creata });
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
      case `${BASE}/movimenti`:
        return route.fulfill({
          json: {
            anno: OGGI.getFullYear(),
            mese: OGGI.getMonth() + 1,
            movimenti: stato.generati ? [AFFITTO_GENERATO] : [],
            totaleEntrate: 0,
            totaleUscite: stato.generati ? 750 : 0,
            saldo: stato.generati ? -750 : 0,
          },
        });
      case `${BASE}/ricorrenze`:
        return route.fulfill({ json: stato.ricorrenze });
      case `${BASE}/categorie`:
        return route.fulfill({ json: CATEGORIE });
      case `${BASE}/modalita-pagamento`:
        return route.fulfill({ json: MODALITA });
      default:
        return route.fulfill({ status: 404, json: { title: 'Non trovato' } });
    }
  });
  return stato;
}

test("crea una ricorrenza mensile vedendo l'anteprima delle prossime date", async ({ page }) => {
  const stato = await prepara(page);
  await page.goto('/tabs/impostazioni/ricorrenze');

  await page.getByRole('button', { name: 'Nuova ricorrenza' }).click();
  const modale = page.locator('app-ricorrenza-modale');
  await modale.locator('ion-input[formcontrolname="nome"] input').fill('Affitto');
  await modale.locator('ion-input.importo input').fill('750');
  await modale.locator('ion-select[formcontrolname="categoriaId"]').click();
  await page.locator('ion-action-sheet button').filter({ hasText: 'Casa' }).click();
  await modale.locator('ion-input[formcontrolname="dataInizio"] input').fill('2027-01-31');

  await expect(modale.locator('.data-prevista')).toHaveText(['31/01/2027', '28/02/2027', '31/03/2027']);
  await expect(modale.locator('.anteprima ion-list-header')).toContainText('ogni mese il 31');
  await page.screenshot({ path: 'test-results/ricorrenze-anteprima.png' });

  await modale.getByRole('button', { name: 'Salva' }).click();

  await expect(modale).toHaveCount(0);
  expect(stato.inviate).toEqual([
    expect.objectContaining({
      nome: 'Affitto',
      tipo: 'Uscita',
      importo: 750,
      categoriaId: 3,
      modalitaPagamentoId: 1,
      frequenza: 'Mensile',
      intervallo: 1,
      dataInizio: '2027-01-31',
      dataFine: null,
      numeroOccorrenze: null,
    }),
  ]);
  const riga = page.locator('ion-item.ricorrenza');
  await expect(riga.locator('h2')).toHaveText('Affitto');
  await expect(riga.locator('.dettaglio')).toHaveText('750,00 € · ogni mese il 31 · prossima 31/01/2027');
});

test('aprendo Movimenti registra i movimenti dovuti e lo segnala', async ({ page }) => {
  const stato = await prepara(page, 1);
  await page.goto('/tabs/movimenti');

  const toast = page.locator('ion-toast[color="success"]');
  await expect(toast).toHaveJSProperty('message', 'Registrato 1 movimento ricorrente');
  await expect(page.locator('ion-icon.ricorrente')).toHaveAttribute('aria-label', 'Da ricorrenza: Affitto');
  expect(stato.esecuzioni).toBe(1);
  await page.screenshot({ path: 'test-results/ricorrenze-generati.png' });
});
