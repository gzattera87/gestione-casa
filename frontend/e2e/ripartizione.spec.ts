import { type Page, expect, test } from '@playwright/test';

/*
 * Ripartizione delle spese: attivazione dalle Impostazioni dell'abitazione, uscita pagata con la
 * carta di un membro (pagatore proposto) e conti tra membri con regolamento da un trasferimento
 * suggerito. Sessione Firebase finta e backend simulato.
 */

const API_KEY = 'AIzaSyBXuqao8OPyDpRVQmqB0n9e43j-YcdDfNg';
const API = 'http://localhost:5236';
const BASE = '/api/v1/abitazioni/1';
const OGGI = new Date();
const ISO_OGGI = `${OGGI.getFullYear()}-${String(OGGI.getMonth() + 1).padStart(2, '0')}-${String(OGGI.getDate()).padStart(2, '0')}`;

const utenteFirebase = {
  uid: 'uid-e2e-ripartizione',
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

const CATEGORIE = [
  {
    id: 3,
    nome: 'Spesa alimentare',
    tipo: 'Uscita',
    icona: 'cart',
    colore: null,
    ordine: 1,
    diSistema: false,
    attiva: true,
    modalitaPagamentoId: null,
    modalitaPagamentoNome: null,
    soglie: [],
    importoNascosto: false,
  },
];

const modalita = (id: number, nome: string, titolareUtenteId: number | null, predefinita = false) => ({
  id,
  nome,
  tipo: titolareUtenteId ? 'Carta' : 'Conto',
  titolareUtenteId,
  titolareNome: titolareUtenteId === 2 ? 'Anna' : null,
  contoId: null,
  contoNome: null,
  intestatarioUnicoContoId: null,
  utilizzabilePerEntrate: true,
  icona: null,
  ordine: id,
  predefinita,
  attiva: true,
});
const MODALITA = [modalita(1, 'Conto comune', null, true), modalita(2, 'Carta Anna', 2)];

const saldo = (utenteId: number, nome: string, pagato: number, dovuto: number, dato = 0, ricevuto = 0) => ({
  utenteId,
  nome,
  exMembro: false,
  pagato,
  dovuto,
  regolatoDato: dato,
  regolatoRicevuto: ricevuto,
  saldo: pagato - dovuto + dato - ricevuto,
});

interface Stato {
  attiva: boolean;
  dal: string | null;
  impostazioniInviate: Record<string, unknown>[];
  movimentiInviati: Record<string, unknown>[];
  regolamentiInviati: Record<string, unknown>[];
}

async function prepara(page: Page, attiva: boolean): Promise<Stato> {
  await page.addInitScript(({ chiave, utente }) => localStorage.setItem(chiave, JSON.stringify(utente)), {
    chiave: `firebase:authUser:${API_KEY}:[DEFAULT]`,
    utente: utenteFirebase,
  });
  await page.route(/googleapis\.com/, (route) => route.abort());

  const stato: Stato = {
    attiva,
    dal: attiva ? '2027-01-01' : null,
    impostazioniInviate: [],
    movimentiInviati: [],
    regolamentiInviati: [],
  };
  const impostazioni = () => ({
    attiva: stato.attiva,
    dal: stato.dal,
    quote: [
      { utenteId: 1, nome: 'Mario', peso: 1, percentuale: 50 },
      { utenteId: 2, nome: 'Anna', peso: 1, percentuale: 50 },
    ],
  });

  await page.route(`${API}/**`, async (route) => {
    const richiesta = route.request();
    const url = new URL(richiesta.url());
    const metodo = richiesta.method();

    if (url.pathname === `${BASE}/ripartizione` && metodo === 'PUT') {
      const body = richiesta.postDataJSON() as { attiva: boolean; dal: string };
      stato.impostazioniInviate.push(body);
      stato.attiva = body.attiva;
      stato.dal = body.dal;
      return route.fulfill({ json: impostazioni() });
    }
    if (url.pathname === `${BASE}/movimenti` && metodo === 'POST') {
      const body = richiesta.postDataJSON() as Record<string, unknown>;
      stato.movimentiInviati.push(body);
      return route.fulfill({ status: 201, json: { id: 50, ...body, avvisiSoglia: [] } });
    }
    if (url.pathname === `${BASE}/ripartizione/regolamenti` && metodo === 'POST') {
      const body = richiesta.postDataJSON() as Record<string, unknown>;
      stato.regolamentiInviati.push(body);
      return route.fulfill({ status: 201, json: { id: 8, ...body } });
    }
    if (url.pathname === `${BASE}/ricorrenze/esegui`) {
      return route.fulfill({ json: { movimentiCreati: 0, ricorrenze: [] } });
    }

    const regolato = stato.regolamentiInviati.length > 0;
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
      case BASE:
        return route.fulfill({
          json: { id: 1, nome: 'Casa Milano', indirizzo: null, ruolo: 'Amministratore', numeroMembri: 2 },
        });
      case `${BASE}/ripartizione`:
        return route.fulfill({ json: impostazioni() });
      case `${BASE}/ripartizione/saldi`:
        return route.fulfill({
          json: {
            al: null,
            membri: [
              saldo(1, 'Mario', 600, 480, 0, regolato ? 120 : 0),
              saldo(2, 'Anna', 360, 480, regolato ? 120 : 0),
            ],
            trasferimenti: regolato
              ? []
              : [{ daUtenteId: 2, daNome: 'Anna', aUtenteId: 1, aNome: 'Mario', importo: 120 }],
          },
        });
      case `${BASE}/ripartizione/regolamenti`:
        return route.fulfill({
          json: stato.regolamentiInviati.map((r, i) => ({
            id: i + 8,
            ...r,
            daNome: 'Anna',
            aNome: 'Mario',
            creatoDaUtenteId: 1,
            creatoDaNome: 'Mario',
            creatoIl: '',
            modificatoIl: '',
          })),
        });
      case `${BASE}/movimenti`:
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

test("l'Amministratore attiva la ripartizione 50/50", async ({ page }) => {
  const stato = await prepara(page, false);
  await page.goto('/tabs/impostazioni/abitazioni/1/ripartizione');

  await expect(page.locator('ion-note.percentuale')).toHaveText(['50%', '50%']);
  await page.locator('ion-toggle.attiva').click();
  await page.getByRole('button', { name: 'Salva' }).click();

  await expect.poll(() => stato.impostazioniInviate.length).toBe(1);
  expect(stato.impostazioniInviate[0]).toEqual({
    attiva: true,
    dal: ISO_OGGI,
    quote: [
      { utenteId: 1, peso: 1 },
      { utenteId: 2, peso: 1 },
    ],
  });
});

test("un'uscita con la carta di Anna propone Anna come pagatore", async ({ page }) => {
  const stato = await prepara(page, true);
  await page.goto('/tabs/movimenti');

  await page.getByRole('button', { name: 'Nuovo movimento' }).click();
  const modale = page.locator('app-movimento-modale');
  await modale.locator('ion-input.importo input').fill('60');
  await modale.locator('ion-select[formcontrolname="categoriaId"]').click();
  await page.locator('ion-action-sheet button').filter({ hasText: 'Spesa alimentare' }).click();
  await expect(modale.locator('ion-select.pagato-da')).toContainText('Soldi comuni');

  await modale.locator('ion-select.modalita-pagamento').click();
  await page.locator('ion-action-sheet button').filter({ hasText: 'Carta Anna' }).click();
  await expect(modale.locator('ion-select.pagato-da')).toContainText('Anna');
  await expect(modale.locator('ion-segment.divisione')).toBeVisible();

  await modale.getByRole('button', { name: 'Salva' }).click();

  await expect(modale).toHaveCount(0);
  expect(stato.movimentiInviati).toEqual([
    expect.objectContaining({ importo: 60, modalitaPagamentoId: 2, pagatoDa: { utenteId: 2 }, divisione: 'Quote' }),
  ]);
});

test('i conti mostrano il trasferimento suggerito e il regolamento li pareggia', async ({ page }) => {
  const stato = await prepara(page, true);
  await page.goto('/tabs/dashboard/conti');

  await expect(page.locator('ion-item.trasferimento')).toContainText('Anna deve');
  await expect(page.locator('ion-item.trasferimento')).toContainText('Mario');
  await page.screenshot({ path: 'test-results/ripartizione-conti.png' });

  await page.getByRole('button', { name: 'Segna come regolato' }).click();
  const modale = page.locator('app-regolamento-modale');
  await expect(modale.locator('ion-input[formcontrolname="importo"] input')).toHaveValue('120,00');
  await modale.getByRole('button', { name: 'Salva' }).click();

  await expect(modale).toHaveCount(0);
  expect(stato.regolamentiInviati).toEqual([{ daUtenteId: 2, aUtenteId: 1, importo: 120, data: ISO_OGGI, nota: null }]);
  await expect(page.locator('ion-list.trasferimenti')).toContainText('I conti sono in pari.');
  await expect(page.locator('ion-list.regolamenti')).toContainText('Anna');
});
