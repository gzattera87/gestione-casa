import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';

import type { Utenza } from '../../core/modelli';

import {
  CARICA_PDFJS,
  CARICA_TESSERACT,
  DIMENSIONE_MASSIMA_FILE,
  LetturaBollettaService,
  PAGINE_MASSIME,
} from './lettura-bolletta.service';

const TESTO_BOLLETTA =
  'EnergiaX S.p.A. Bolletta energia elettrica Fattura n. 2026/123456 Data emissione 10/01/2027 ' +
  'Periodo di fatturazione dal 01/11/2026 al 31/12/2026 Consumo fatturato 420 kWh Totale da pagare € 118,60 ' +
  'Scadenza 20/01/2027';

const UTENZE: Utenza[] = [
  {
    id: 1,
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
  },
];

const pdf = (nome = 'bolletta.pdf') => new File(['%PDF-1.7 finto'], nome, { type: 'application/pdf' });
const foto = () => new File(['jpeg finto'], 'foto.jpg', { type: 'image/jpeg' });

/** pdf.js simulato: `testiPagine` è il testo di ciascuna pagina. */
function pdfjsFinto(testiPagine: string[], errore?: { name: string }) {
  const pagina = (testo: string) => ({
    getTextContent: vi.fn().mockResolvedValue({ items: [{ str: testo, hasEOL: true }] }),
    getViewport: vi.fn().mockReturnValue({ width: 595, height: 842 }),
    render: vi.fn().mockReturnValue({ promise: Promise.resolve() }),
    cleanup: vi.fn(),
  });
  const pagine = testiPagine.map(pagina);
  const documento = { numPages: pagine.length, getPage: vi.fn(async (n: number) => pagine[n - 1]) };
  const destroy = vi.fn().mockResolvedValue(undefined);
  const getDocument = vi.fn(() => ({
    promise: errore ? Promise.reject(errore) : Promise.resolve(documento),
    destroy,
  }));
  return { modulo: { getDocument, GlobalWorkerOptions: {} }, documento, destroy, pagine };
}

/** Tesseract simulato: `testo` è la risposta per ogni pagina. */
function tesseractFinto(testo: string) {
  let logger: ((m: { status: string; progress: number }) => void) | undefined;
  const avanzamenti: number[] = [];
  const terminate = vi.fn().mockResolvedValue(undefined);
  const recognize = vi.fn(async () => {
    logger?.({ status: 'recognizing text', progress: 0.5 });
    return { data: { text: testo } };
  });
  const createWorker = vi.fn(async (_lingua: string, _oem: number, opzioni: { logger: typeof logger }) => {
    logger = opzioni.logger;
    return { recognize, terminate };
  });
  return { modulo: { createWorker }, createWorker, recognize, terminate, avanzamenti };
}

describe('LetturaBollettaService', () => {
  let pdfjs: ReturnType<typeof pdfjsFinto>;
  let tesseract: ReturnType<typeof tesseractFinto>;

  function servizio(opzioni?: { pdfjs?: typeof pdfjs; tesseract?: typeof tesseract }) {
    pdfjs = opzioni?.pdfjs ?? pdfjsFinto([TESTO_BOLLETTA]);
    tesseract = opzioni?.tesseract ?? tesseractFinto(TESTO_BOLLETTA);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: CARICA_PDFJS, useValue: async () => pdfjs.modulo },
        { provide: CARICA_TESSERACT, useValue: async () => tesseract.modulo },
      ],
    });
    return TestBed.inject(LetturaBollettaService);
  }

  beforeEach(() => {
    vi.stubGlobal('createImageBitmap', vi.fn().mockResolvedValue({ width: 4000, height: 3000, close: vi.fn() }));
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue({ drawImage: vi.fn() } as never);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  describe('validazione del file', () => {
    it('rifiuta un formato non supportato', async () => {
      const s = servizio();
      const esito = await s.leggi(new File(['x'], 'nota.txt', { type: 'text/plain' }), UTENZE);

      expect(esito).toBeNull();
      expect(s.stato()).toBe('errore');
      expect(s.codiceErrore()).toBe('tipo');
      expect(s.messaggio()).toContain('Formato non supportato');
      expect(pdfjs.modulo.getDocument).not.toHaveBeenCalled();
    });

    it('rifiuta un file oltre 20 MB', async () => {
      const s = servizio();
      const grande = pdf();
      Object.defineProperty(grande, 'size', { value: DIMENSIONE_MASSIMA_FILE + 1 });

      expect(await s.leggi(grande, UTENZE)).toBeNull();
      expect(s.codiceErrore()).toBe('dimensione');
      expect(s.messaggio()).toContain('20 MB');
    });
  });

  describe('PDF con testo', () => {
    it('legge il testo nativo senza usare l’OCR e suggerisce l’utenza', async () => {
      const s = servizio();
      const esito = await s.leggi(pdf(), UTENZE);

      expect(s.stato()).toBe('ok');
      expect(esito?.dati.importo?.valore).toBe(118.6);
      expect(esito?.dati.dataScadenza?.valore).toBe('2027-01-20');
      expect(esito?.utenza?.id).toBe(1);
      expect(tesseract.createWorker).not.toHaveBeenCalled();
      expect(pdfjs.destroy).toHaveBeenCalled();
    });

    it('legge al massimo le prime 4 pagine', async () => {
      const s = servizio({ pdfjs: pdfjsFinto(Array(7).fill(TESTO_BOLLETTA)) });
      await s.leggi(pdf(), UTENZE);

      expect(pdfjs.documento.getPage).toHaveBeenCalledTimes(PAGINE_MASSIME);
    });

    it('un PDF con testo si legge anche se il motore OCR non è disponibile', async () => {
      const s = servizio();
      tesseract.createWorker.mockRejectedValue(new Error('rete assente'));

      expect((await s.leggi(pdf(), UTENZE))?.dati.importo?.valore).toBe(118.6);
      expect(s.stato()).toBe('ok');
    });

    it('nessun dato riconosciuto: stato "vuoto"', async () => {
      const testo =
        'Gentile cliente, la ringraziamo per aver scelto i nostri servizi e le auguriamo una buona giornata.';
      const s = servizio({ pdfjs: pdfjsFinto([testo]) });
      const esito = await s.leggi(pdf(), UTENZE);

      expect(s.stato()).toBe('vuoto');
      expect(esito?.dati.importo).toBeNull();
      expect(esito?.utenza).toBeNull();
    });
  });

  describe('PDF scansionato e foto: OCR', () => {
    it('un PDF senza testo è letto con l’OCR, una pagina alla volta', async () => {
      const s = servizio({ pdfjs: pdfjsFinto(['', ' ']) });
      const esito = await s.leggi(pdf(), UTENZE);

      expect(tesseract.createWorker).toHaveBeenCalledWith('ita', 1, expect.objectContaining({ gzip: true }));
      expect(tesseract.recognize).toHaveBeenCalledTimes(2);
      expect(esito?.dati.importo?.valore).toBe(118.6);
      expect(tesseract.terminate).toHaveBeenCalledTimes(1);
    });

    it('usa i dati del motore serviti dall’app, non un CDN', async () => {
      const s = servizio();
      await s.leggi(foto(), UTENZE);

      const opzioni = tesseract.createWorker.mock.calls[0][2] as unknown as Record<string, string>;
      for (const chiave of ['workerPath', 'corePath', 'langPath']) {
        expect(opzioni[chiave]).toContain('/assets/ocr/');
        expect(opzioni[chiave]).not.toContain('jsdelivr');
      }
    });

    it('una foto è ridimensionata al lato lungo di 2000 px e letta', async () => {
      const s = servizio();
      const esito = await s.leggi(foto(), UTENZE);

      const canvas = tesseract.recognize.mock.calls[0] as unknown as [HTMLCanvasElement];
      expect(canvas[0]).toBeInstanceOf(HTMLCanvasElement);
      expect(esito?.dati.importo?.valore).toBe(118.6);
      expect(s.stato()).toBe('ok');
      expect(pdfjs.modulo.getDocument).not.toHaveBeenCalled();
    });

    it('riporta l’avanzamento e lo porta a 1 a fine lettura', async () => {
      const s = servizio();
      const visti: number[] = [];
      tesseract.recognize.mockImplementation((async () => {
        // il logger del motore è già stato agganciato da createWorker
        visti.push(s.avanzamento());
        return { data: { text: TESTO_BOLLETTA } };
      }) as never);

      await s.leggi(foto(), UTENZE);

      expect(s.avanzamento()).toBe(1);
      expect(visti[0]).toBeLessThan(1);
    });

    it('il worker è terminato a fine lettura', async () => {
      const s = servizio();
      await s.leggi(foto(), UTENZE);

      expect(tesseract.terminate).toHaveBeenCalledTimes(1);
    });

    it('il worker è terminato anche se il riconoscimento fallisce', async () => {
      const s = servizio();
      tesseract.recognize.mockRejectedValue(new Error('boom'));

      expect(await s.leggi(foto(), UTENZE)).toBeNull();
      expect(s.stato()).toBe('errore');
      expect(s.codiceErrore()).toBe('fallita');
      expect(tesseract.terminate).toHaveBeenCalledTimes(1);
    });
  });

  describe('errori', () => {
    it('PDF protetto da password', async () => {
      const s = servizio({ pdfjs: pdfjsFinto([], { name: 'PasswordException' }) });

      expect(await s.leggi(pdf(), UTENZE)).toBeNull();
      expect(s.codiceErrore()).toBe('pdf-protetto');
      expect(s.messaggio()).toContain('password');
    });

    it('PDF danneggiato', async () => {
      const s = servizio({ pdfjs: pdfjsFinto([], { name: 'InvalidPDFException' }) });

      expect(await s.leggi(pdf(), UTENZE)).toBeNull();
      expect(s.codiceErrore()).toBe('pdf-non-valido');
      expect(s.messaggio()).toContain('danneggiato');
    });

    it('motore OCR non caricabile: serve la connessione per la prima lettura da foto', async () => {
      const s = servizio();
      tesseract.createWorker.mockRejectedValue(new Error('rete assente'));

      expect(await s.leggi(foto(), UTENZE)).toBeNull();
      expect(s.stato()).toBe('errore');
      expect(s.codiceErrore()).toBe('ocr-non-disponibile');
      expect(s.messaggio()).toContain('Serve la connessione per la prima lettura da foto');
    });

    it('errore generico di lettura', async () => {
      const s = servizio({ pdfjs: pdfjsFinto([], { name: 'UnknownErrorException' }) });

      expect(await s.leggi(pdf(), UTENZE)).toBeNull();
      expect(s.codiceErrore()).toBe('fallita');
    });
  });

  describe('annullamento e privacy', () => {
    it('annulla interrompe la lettura, termina il worker e scarta tutto', async () => {
      const s = servizio();
      let rifiuta!: (e: Error) => void;
      tesseract.terminate.mockImplementation(async () => rifiuta(new Error('terminato')));
      tesseract.recognize.mockImplementation((() => new Promise((_, rej) => (rifiuta = rej))) as never);

      const lettura = s.leggi(foto(), UTENZE);
      await vi.waitFor(() => expect(tesseract.recognize).toHaveBeenCalled());
      s.annulla();

      expect(await lettura).toBeNull();
      expect(s.stato()).toBe('inattivo');
      expect(s.avanzamento()).toBe(0);
      expect(s.messaggio()).toBeNull();
      expect(tesseract.terminate).toHaveBeenCalled();
    });

    it('durante la lettura non parte alcuna richiesta HTTP e nulla è scritto negli storage né nei log', async () => {
      const s = servizio();
      const http = TestBed.inject(HttpTestingController);
      const setItem = vi.spyOn(Storage.prototype, 'setItem');
      const log = [
        vi.spyOn(console, 'log').mockImplementation(() => undefined),
        vi.spyOn(console, 'info').mockImplementation(() => undefined),
        vi.spyOn(console, 'warn').mockImplementation(() => undefined),
        vi.spyOn(console, 'error').mockImplementation(() => undefined),
        vi.spyOn(console, 'debug').mockImplementation(() => undefined),
      ];

      await s.leggi(pdf(), UTENZE);
      await s.leggi(foto(), UTENZE);

      http.expectNone(() => true);
      expect(setItem).not.toHaveBeenCalled();
      for (const spia of log) {
        expect(spia).not.toHaveBeenCalled();
      }
    });
  });
});
