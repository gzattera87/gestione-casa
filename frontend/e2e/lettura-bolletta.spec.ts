import { type Page, expect, test } from '@playwright/test';

/*
 * Lettura di una bolletta da PDF end-to-end (profilo "Pixel 7"): sessione Firebase finta, backend
 * simulato e un PDF digitale generato al volo. Il documento non deve mai raggiungere l'API: la
 * sola richiesta con corpo è il salvataggio, che contiene i campi del modulo.
 */

const API_KEY = 'AIzaSyBXuqao8OPyDpRVQmqB0n9e43j-YcdDfNg';
const API = 'http://localhost:5236';

const utenteFirebase = {
  uid: 'uid-e2e-lettura',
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

const utenza = {
  id: 10,
  nome: 'Luce casa',
  tipo: 'Luce',
  fornitoreId: 1,
  fornitoreNome: 'EnergiaX',
  codiceFornitura: null,
  unitaMisura: 'kWh',
  modalitaPagamentoId: null,
  modalitaPagamentoNome: null,
  attiva: true,
  pagamentoAutomatico: false,
};

/** PDF a una pagina con testo selezionabile, con tabella dei riferimenti corretta. */
function pdfConTesto(righe: string[]): Buffer {
  const flusso = `BT /F1 11 Tf 40 780 Td 16 TL ${righe.map((r) => `(${r}) Tj T*`).join(' ')} ET`;
  const oggetti = [
    '<< /Type /Catalog /Pages 2 0 R >>',
    '<< /Type /Pages /Kids [3 0 R] /Count 1 >>',
    '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>',
    `<< /Length ${flusso.length} >>\nstream\n${flusso}\nendstream`,
    '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>',
  ];
  let pdf = '%PDF-1.4\n';
  const offset: number[] = [];
  oggetti.forEach((corpo, i) => {
    offset.push(pdf.length);
    pdf += `${i + 1} 0 obj\n${corpo}\nendobj\n`;
  });
  const xref = pdf.length;
  pdf += `xref\n0 ${oggetti.length + 1}\n0000000000 65535 f \n`;
  pdf += offset.map((o) => `${String(o).padStart(10, '0')} 00000 n \n`).join('');
  pdf += `trailer\n<< /Size ${oggetti.length + 1} /Root 1 0 R >>\nstartxref\n${xref}\n%%EOF`;
  return Buffer.from(pdf, 'latin1');
}

async function prepara(page: Page): Promise<{ chiamate: string[]; corpi: string[] }> {
  await page.addInitScript(({ chiave, utente }) => localStorage.setItem(chiave, JSON.stringify(utente)), {
    chiave: `firebase:authUser:${API_KEY}:[DEFAULT]`,
    utente: utenteFirebase,
  });
  await page.route(/googleapis\.com/, (route) => route.abort());

  const chiamate: string[] = [];
  const corpi: string[] = [];
  await page.route(`${API}/**`, async (route) => {
    const richiesta = route.request();
    const url = new URL(richiesta.url());
    chiamate.push(`${richiesta.method()} ${url.pathname}`);
    if (richiesta.postData()) {
      corpi.push(richiesta.postData() ?? '');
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
      case '/api/v1/abitazioni/1/utenze':
        return route.fulfill({ json: [utenza] });
      case '/api/v1/abitazioni/1/bollette':
        if (richiesta.method() === 'POST') {
          return route.fulfill({ status: 201, json: { id: 1, avvisi: [] } });
        }
        return route.fulfill({ json: [] });
      case '/api/v1/abitazioni/1/modalita-pagamento':
      case '/api/v1/abitazioni/1/categorie':
        return route.fulfill({ json: [] });
      default:
        return route.fulfill({ status: 404, json: { title: 'Non trovato' } });
    }
  });
  return { chiamate, corpi };
}

test('carica un PDF digitale: il modulo si precompila ed evidenzia, si corregge l’importo e si salva', async ({
  page,
}) => {
  const { chiamate, corpi } = await prepara(page);
  const pdf = pdfConTesto([
    'EnergiaX S.p.A. - Bolletta energia elettrica',
    'Fattura n. 2026/123456 Data emissione 10/01/2027',
    'Periodo di fatturazione dal 01/11/2026 al 31/12/2026',
    'Consumo fatturato 420 kWh',
    'Totale da pagare 118,60 EUR',
    'Scadenza 20/01/2027',
  ]);

  await page.goto('/tabs/bollette');
  // La modale riceve le utenze già caricate all'apertura (e preseleziona l'unica): prima si aspettano.
  await expect(page.locator('app-bollette ion-select').first().locator('ion-select-option')).toHaveCount(2);
  await page.getByRole('button', { name: 'Nuova bolletta' }).click();
  const modale = page.locator('app-bolletta-modale');
  await expect(modale.getByText('Carica PDF')).toBeVisible();
  const chiamatePrima = chiamate.length;

  await modale.locator('input[type=file]').nth(1).setInputFiles({
    name: 'bolletta.pdf',
    mimeType: 'application/pdf',
    buffer: pdf,
  });

  // Il modulo è precompilato.
  const importo = modale.locator('ion-input[formcontrolname=importo] input');
  await expect(importo).toHaveValue('118,60');
  await expect(modale.locator('ion-input[formcontrolname=dataScadenza] input')).toHaveValue('2027-01-20');
  await expect(modale.locator('ion-input[formcontrolname=periodoDal] input')).toHaveValue('2026-11-01');
  await expect(modale.locator('ion-input[formcontrolname=periodoAl] input')).toHaveValue('2026-12-31');
  await expect(modale.locator('ion-input[formcontrolname=consumo] input')).toHaveValue('420');
  await expect(modale.locator('ion-input[formcontrolname=numeroDocumento] input')).toHaveValue('2026/123456');

  // I campi letti sono evidenziati e annunciati; nulla è stato ancora salvato.
  const evidenziatoImporto = modale.locator('ion-item.letto').filter({
    has: page.locator('ion-input[formcontrolname=importo]'),
  });
  await expect(evidenziatoImporto).toHaveCount(1);
  await expect(evidenziatoImporto).toContainText('letto dal documento');
  await expect(modale.getByText(/Letti \d+ campi: controlla prima di salvare/)).toBeVisible();
  expect(chiamate.slice(chiamatePrima).filter((c) => c.startsWith('POST'))).toEqual([]);

  // Correggendo l'importo l'evidenziazione sparisce.
  await importo.fill('120,00');
  await expect(evidenziatoImporto).toHaveCount(0);

  const salvataggio = page.waitForRequest((r) => r.method() === 'POST' && r.url().endsWith('/bollette'));
  await page.getByRole('button', { name: 'Salva' }).click();
  const richiesta = (await salvataggio).postDataJSON() as Record<string, unknown>;

  expect(richiesta).toMatchObject({
    utenzaId: 10,
    importo: 120,
    dataScadenza: '2027-01-20',
    periodoDal: '2026-11-01',
    periodoAl: '2026-12-31',
    consumo: 420,
    numeroDocumento: '2026/123456',
    dataEmissione: '2027-01-10',
  });
  // Solo i campi del modulo: il documento non viaggia mai.
  expect(corpi).toHaveLength(1);
  expect(corpi[0]).not.toContain('%PDF');
  expect(Object.keys(richiesta).sort()).toEqual(
    [
      'utenzaId',
      'conguaglio',
      'quotaConguaglio',
      'periodoDal',
      'periodoAl',
      'importo',
      'dataScadenza',
      'consumo',
      'numeroDocumento',
      'dataEmissione',
      'note',
    ].sort(),
  );
});
