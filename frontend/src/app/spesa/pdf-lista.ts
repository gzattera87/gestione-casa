import type { jsPDF } from 'jspdf';

import type { ListaSpesa } from '../core/modelli';

import { descriviArticolo, righeDaAcquistare } from './esportazione-lista';

// A4 verticale, misure in millimetri.
const MARGINE = 15;
const LARGHEZZA = 210;
const FONDO = 282;
const CASELLA = 4;
const INIZIO_TESTO = MARGINE + CASELLA + 4;
const INTERLINEA = 6;
const SPAZIO_TRA_RIGHE = 3;

/**
 * I font standard del PDF coprono solo il set Windows-1252: le emoji si tolgono e gli altri caratteri
 * non disponibili diventano "?", altrimenti l'intera riga uscirebbe illeggibile.
 */
function stampabile(testo: string): string {
  return testo
    .replace(/\p{Extended_Pictographic}|\u200d|\ufe0f/gu, '')
    .replace(/[^\x20-\x7e\xa0-\xff€‚ƒ„…†‡ˆ‰Š‹ŒŽ‘’“”•–—˜™š›œžŸ]/gu, '?')
    .trim();
}

/** Titolo, data di stampa e una riga con la casella vuota per ogni articolo da acquistare. */
export async function creaDocumento(lista: ListaSpesa, oggi: Date): Promise<jsPDF> {
  // Import dinamico: la libreria si scarica solo quando si stampa.
  const { jsPDF } = await import('jspdf');
  const doc = new jsPDF({ unit: 'mm', format: 'a4' });

  doc.setFont('helvetica', 'bold').setFontSize(18);
  const titolo: string[] = doc.splitTextToSize(stampabile(lista.nome), LARGHEZZA - 2 * MARGINE);
  let y = 22;
  doc.text(titolo, MARGINE, y);
  y += titolo.length * 8;

  doc.setFont('helvetica', 'normal').setFontSize(10);
  const data = oggi.toLocaleDateString('it-IT', { day: '2-digit', month: '2-digit', year: 'numeric' });
  doc.text(`Stampata il ${data}`, MARGINE, y);
  y += 12;

  doc.setFontSize(12).setLineWidth(0.3);
  for (const articolo of righeDaAcquistare(lista)) {
    const righe: string[] = doc.splitTextToSize(
      stampabile(descriviArticolo(articolo)),
      LARGHEZZA - INIZIO_TESTO - MARGINE,
    );
    // Un articolo non si divide tra due pagine.
    if (y + (righe.length - 1) * INTERLINEA > FONDO) {
      doc.addPage();
      y = 20;
    }
    // La casella è disegnata, non un carattere: non dipende dai font.
    doc.rect(MARGINE, y - CASELLA + 0.5, CASELLA, CASELLA);
    righe.forEach((riga, i) => doc.text(riga, INIZIO_TESTO, y + i * INTERLINEA));
    y += righe.length * INTERLINEA + SPAZIO_TRA_RIGHE;
  }
  return doc;
}

export function nomeFilePdf(nomeLista: string): string {
  // eslint-disable-next-line no-control-regex
  return `Lista spesa - ${nomeLista.replace(/[\\/:*?"<>|\x00-\x1f]/g, '-')}.pdf`;
}

export async function generaPdfLista(lista: ListaSpesa, oggi: Date): Promise<File> {
  const doc = await creaDocumento(lista, oggi);
  return new File([doc.output('arraybuffer')], nomeFilePdf(lista.nome), { type: 'application/pdf' });
}

/** Foglio di condivisione del dispositivo (da cui stampare, salvare o inviare) o, se manca, download. */
export async function consegnaPdf(file: File): Promise<void> {
  if (navigator.canShare?.({ files: [file] })) {
    try {
      await navigator.share({ files: [file] });
      return;
    } catch (errore) {
      // Foglio chiuso dall'utente. Ogni altro errore (es. gesto scaduto) ripiega sul download.
      if ((errore as Error).name === 'AbortError') {
        return;
      }
    }
  }
  const url = URL.createObjectURL(file);
  const link = document.createElement('a');
  link.href = url;
  link.download = file.name;
  link.click();
  // Non subito: alcuni browser leggono il blob dopo il click.
  setTimeout(() => URL.revokeObjectURL(url), 60_000);
}
