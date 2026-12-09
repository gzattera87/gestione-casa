import { Injectable, InjectionToken, inject, signal } from '@angular/core';
import type * as Pdfjs from 'pdfjs-dist';
import type * as Tesseract from 'tesseract.js';

import type { Utenza } from '../../core/modelli';

import type { DatiLetti } from './estrai-dati-bolletta';
import { contaCampiLetti, estraiDatiBolletta, suggerisciUtenza } from './estrai-dati-bolletta';

/*
 * Lettura locale di una bolletta (PDF o foto). Il documento e il testo estratto vivono solo nelle
 * variabili locali di `leggi`: non sono inviati, né salvati, né scritti nei log.
 */

export const DIMENSIONE_MASSIMA_FILE = 20 * 1024 * 1024;
export const PAGINE_MASSIME = 4;
/** Sotto questa soglia di caratteri utili un PDF è considerato scansionato (privo di testo). */
export const CARATTERI_MINIMI_PDF = 80;
/** Lato lungo massimo (px) di foto e pagine rasterizzate prima dell'OCR. */
export const LATO_MASSIMO_PX = 2000;

const TIPI_IMMAGINE = ['image/jpeg', 'image/png', 'image/webp'];

export type StatoLettura = 'inattivo' | 'lettura' | 'ok' | 'vuoto' | 'errore';

export type CodiceErroreLettura =
  'tipo' | 'dimensione' | 'pdf-protetto' | 'pdf-non-valido' | 'ocr-non-disponibile' | 'fallita';

const MESSAGGI: Record<CodiceErroreLettura, string> = {
  tipo: 'Formato non supportato: scegli un PDF oppure una foto JPEG, PNG o WebP.',
  dimensione: 'Il file è troppo grande: il limite è 20 MB.',
  'pdf-protetto': 'Il PDF è protetto da password: non posso leggerlo. Compila i dati a mano.',
  'pdf-non-valido': 'Il PDF è danneggiato o non valido. Compila i dati a mano.',
  'ocr-non-disponibile':
    'Serve la connessione per la prima lettura da foto: il motore di riconoscimento non è ancora disponibile. I PDF con testo selezionabile si leggono comunque.',
  fallita: 'Non sono riuscito a leggere il documento. Compila i dati a mano.',
};

export class LetturaBollettaErrore extends Error {
  constructor(readonly codice: CodiceErroreLettura) {
    super(MESSAGGI[codice]);
    this.name = 'LetturaBollettaErrore';
  }
}

export interface EsitoLettura {
  dati: DatiLetti;
  /** Utenza suggerita, solo se la corrispondenza è univoca. */
  utenza: Utenza | null;
}

/** Caricamento lazy dei motori: le librerie entrano nel bundle solo alla prima lettura. */
export const CARICA_PDFJS = new InjectionToken<() => Promise<typeof Pdfjs>>('CARICA_PDFJS', {
  providedIn: 'root',
  factory: () => () => import('pdfjs-dist'),
});

export const CARICA_TESSERACT = new InjectionToken<() => Promise<typeof Tesseract>>('CARICA_TESSERACT', {
  providedIn: 'root',
  factory: () => async () => {
    // Modulo CommonJS: a seconda del bundler le funzioni sono sul modulo o sull'export predefinito.
    const modulo = (await import('tesseract.js')) as unknown as { default?: typeof Tesseract };
    return modulo.default ?? (modulo as unknown as typeof Tesseract);
  },
});

/** URL assoluto di un asset del motore (i worker non risolvono i percorsi relativi). */
function percorsoAsset(nome: string): string {
  return new URL(`assets/ocr/${nome}`, document.baseURI).href;
}

function erroreAnnullamento(): DOMException {
  return new DOMException('Lettura annullata', 'AbortError');
}

function eAnnullamento(errore: unknown): boolean {
  return errore instanceof DOMException && errore.name === 'AbortError';
}

@Injectable({ providedIn: 'root' })
export class LetturaBollettaService {
  private readonly caricaPdfjs = inject(CARICA_PDFJS);
  private readonly caricaTesseract = inject(CARICA_TESSERACT);

  readonly stato = signal<StatoLettura>('inattivo');
  /** Avanzamento della lettura, da 0 a 1. */
  readonly avanzamento = signal(0);
  /** Messaggio dell'ultimo errore, quando lo stato è `errore`. */
  readonly messaggio = signal<string | null>(null);
  readonly codiceErrore = signal<CodiceErroreLettura | null>(null);

  private controllo: AbortController | null = null;

  /** Interrompe la lettura in corso e scarta tutto. */
  annulla(): void {
    this.controllo?.abort();
  }

  /** Riporta il servizio a riposo (es. alla chiusura del modale). */
  azzera(): void {
    this.annulla();
    this.stato.set('inattivo');
    this.avanzamento.set(0);
    this.messaggio.set(null);
    this.codiceErrore.set(null);
  }

  /**
   * Legge il documento e restituisce i dati riconosciuti, oppure `null` se la lettura è stata
   * rifiutata, annullata o è fallita (lo stato e il messaggio dicono perché).
   */
  async leggi(file: File, utenze: Utenza[]): Promise<EsitoLettura | null> {
    if (this.stato() === 'lettura') {
      return null;
    }
    this.messaggio.set(null);
    this.codiceErrore.set(null);
    this.avanzamento.set(0);

    const controllo = new AbortController();
    this.controllo = controllo;

    try {
      this.validaFile(file);
      this.stato.set('lettura');

      // Il testo estratto esiste solo qui dentro e non lascia questa funzione.
      const testo = await this.leggiTesto(file, controllo.signal);
      controllo.signal.throwIfAborted();

      const dati = estraiDatiBolletta(testo);
      const utenza = suggerisciUtenza(testo, utenze);
      this.avanzamento.set(1);
      this.stato.set(contaCampiLetti(dati) === 0 && !utenza ? 'vuoto' : 'ok');
      return { dati, utenza };
    } catch (errore) {
      if (eAnnullamento(errore) || controllo.signal.aborted) {
        this.stato.set('inattivo');
        this.avanzamento.set(0);
        return null;
      }
      const codice = errore instanceof LetturaBollettaErrore ? errore.codice : 'fallita';
      this.codiceErrore.set(codice);
      this.messaggio.set(MESSAGGI[codice]);
      this.stato.set('errore');
      return null;
    } finally {
      if (this.controllo === controllo) {
        this.controllo = null;
      }
    }
  }

  private validaFile(file: File): void {
    const eUnPdf = file.type === 'application/pdf' || (!file.type && /\.pdf$/i.test(file.name));
    if (!eUnPdf && !TIPI_IMMAGINE.includes(file.type)) {
      throw new LetturaBollettaErrore('tipo');
    }
    if (file.size > DIMENSIONE_MASSIMA_FILE) {
      throw new LetturaBollettaErrore('dimensione');
    }
  }

  private async leggiTesto(file: File, segnale: AbortSignal): Promise<string> {
    const eUnPdf = file.type === 'application/pdf' || (!file.type && /\.pdf$/i.test(file.name));
    return eUnPdf ? this.leggiPdf(file, segnale) : this.leggiImmagine(file, segnale);
  }

  // -------------------------------------------------------------------------------------------
  // PDF
  // -------------------------------------------------------------------------------------------

  private async leggiPdf(file: File, segnale: AbortSignal): Promise<string> {
    const pdfjs = await this.caricaPdfjs();
    pdfjs.GlobalWorkerOptions.workerSrc = percorsoAsset('pdf.worker.min.mjs');
    segnale.throwIfAborted();

    const dati = new Uint8Array(await file.arrayBuffer());
    const compito = pdfjs.getDocument({ data: dati });
    const annullaCompito = (): void => void compito.destroy();
    segnale.addEventListener('abort', annullaCompito, { once: true });

    try {
      let pdf: Pdfjs.PDFDocumentProxy;
      try {
        pdf = await compito.promise;
      } catch (errore) {
        throw this.classificaErrorePdf(errore);
      }
      segnale.throwIfAborted();

      const pagine = Math.min(pdf.numPages, PAGINE_MASSIME);
      this.avanzamento.set(0.05);

      let testo = '';
      for (let numero = 1; numero <= pagine; numero++) {
        segnale.throwIfAborted();
        const pagina = await pdf.getPage(numero);
        const contenuto = await pagina.getTextContent();
        for (const voce of contenuto.items) {
          if ('str' in voce) {
            testo += voce.str + (voce.hasEOL ? '\n' : ' ');
          }
        }
        testo += '\n';
        pagina.cleanup();
      }

      if (testo.replace(/\s/g, '').length >= CARATTERI_MINIMI_PDF) {
        return testo;
      }

      // PDF scansionato: si rasterizza una pagina alla volta e si legge con l'OCR.
      return await this.ocr(
        segnale,
        pagine,
        async (indice) => {
          const pagina = await pdf.getPage(indice + 1);
          try {
            const base = pagina.getViewport({ scale: 1 });
            const scala = Math.min(2, LATO_MASSIMO_PX / Math.max(base.width, base.height));
            const viewport = pagina.getViewport({ scale: scala });
            const canvas = document.createElement('canvas');
            canvas.width = Math.ceil(viewport.width);
            canvas.height = Math.ceil(viewport.height);
            await pagina.render({ canvas, viewport }).promise;
            return canvas;
          } finally {
            pagina.cleanup();
          }
        },
        0.1,
      );
    } finally {
      segnale.removeEventListener('abort', annullaCompito);
      await compito.destroy().catch(() => undefined);
    }
  }

  private classificaErrorePdf(errore: unknown): LetturaBollettaErrore {
    const nome = (errore as { name?: string } | null)?.name;
    if (nome === 'PasswordException') {
      return new LetturaBollettaErrore('pdf-protetto');
    }
    if (nome === 'InvalidPDFException' || nome === 'FormatError') {
      return new LetturaBollettaErrore('pdf-non-valido');
    }
    return new LetturaBollettaErrore('fallita');
  }

  // -------------------------------------------------------------------------------------------
  // Immagini
  // -------------------------------------------------------------------------------------------

  private async leggiImmagine(file: File, segnale: AbortSignal): Promise<string> {
    return this.ocr(segnale, 1, () => this.ridimensiona(file), 0.05);
  }

  /** Foto ridimensionata al lato lungo massimo; il bitmap è rilasciato subito. */
  private async ridimensiona(file: File): Promise<HTMLCanvasElement> {
    const bitmap = await createImageBitmap(file);
    try {
      const scala = Math.min(1, LATO_MASSIMO_PX / Math.max(bitmap.width, bitmap.height));
      const canvas = document.createElement('canvas');
      canvas.width = Math.max(1, Math.round(bitmap.width * scala));
      canvas.height = Math.max(1, Math.round(bitmap.height * scala));
      canvas.getContext('2d')?.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
      return canvas;
    } finally {
      bitmap.close();
    }
  }

  // -------------------------------------------------------------------------------------------
  // OCR
  // -------------------------------------------------------------------------------------------

  /**
   * Riconosce il testo di `pagine` immagini fornite una alla volta da `immagine`. Il worker è
   * sempre terminato, a lettura finita, in errore o su annullamento; i canvas sono rilasciati.
   */
  private async ocr(
    segnale: AbortSignal,
    pagine: number,
    immagine: (indice: number) => Promise<HTMLCanvasElement>,
    avvio: number,
  ): Promise<string> {
    let worker: Tesseract.Worker | null = null;
    const terminaSuAnnullamento = (): void => void worker?.terminate();
    segnale.addEventListener('abort', terminaSuAnnullamento, { once: true });

    let paginaCorrente = 0;
    const imposta = (parte: number): void => {
      const totale = (paginaCorrente + parte) / pagine;
      this.avanzamento.set(Math.min(0.99, avvio + (1 - avvio) * totale));
    };

    try {
      try {
        const tesseract = await this.caricaTesseract();
        segnale.throwIfAborted();
        worker = await tesseract.createWorker('ita', 1, {
          workerPath: percorsoAsset('worker.min.js'),
          corePath: percorsoAsset(''),
          langPath: percorsoAsset(''),
          cacheMethod: 'none',
          gzip: true,
          logger: (messaggio) => {
            if (messaggio.status === 'recognizing text') {
              imposta(messaggio.progress);
            }
          },
        });
      } catch (errore) {
        if (eAnnullamento(errore) || segnale.aborted) {
          throw erroreAnnullamento();
        }
        throw new LetturaBollettaErrore('ocr-non-disponibile');
      }

      let testo = '';
      for (paginaCorrente = 0; paginaCorrente < pagine; paginaCorrente++) {
        segnale.throwIfAborted();
        const canvas = await immagine(paginaCorrente);
        try {
          const risultato = await worker.recognize(canvas);
          testo += risultato.data.text + '\n';
        } finally {
          canvas.width = 0;
          canvas.height = 0;
        }
        imposta(0);
      }
      return testo;
    } catch (errore) {
      if (segnale.aborted) {
        throw erroreAnnullamento();
      }
      throw errore instanceof LetturaBollettaErrore ? errore : new LetturaBollettaErrore('fallita');
    } finally {
      segnale.removeEventListener('abort', terminaSuAnnullamento);
      await worker?.terminate().catch(() => undefined);
    }
  }
}
