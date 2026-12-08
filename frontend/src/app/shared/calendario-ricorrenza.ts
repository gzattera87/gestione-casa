import type { FrequenzaRicorrenza } from '../core/modelli';

/** Regola di ripetizione di una ricorrenza (date ISO yyyy-MM-dd). */
export interface RegolaRicorrenza {
  frequenza: FrequenzaRicorrenza;
  intervallo: number;
  dataInizio: string;
  dataFine?: string | null;
  numeroOccorrenze?: number | null;
}

function leggi(iso: string): { anno: number; mese: number; giorno: number } {
  const [anno, mese, giorno] = iso.split('-').map(Number);
  return { anno, mese, giorno };
}

function scrivi(anno: number, mese: number, giorno: number): string {
  return `${String(anno).padStart(4, '0')}-${String(mese).padStart(2, '0')}-${String(giorno).padStart(2, '0')}`;
}

function giorniNelMese(anno: number, mese: number): number {
  return new Date(Date.UTC(anno, mese, 0)).getUTCDate();
}

/** Stesso giorno `mesi` mesi dopo, o l'ultimo giorno del mese se quel giorno non esiste. */
function aggiungiMesi(iso: string, mesi: number): string {
  const { anno, mese, giorno } = leggi(iso);
  const indice = anno * 12 + (mese - 1) + mesi;
  const nuovoAnno = Math.floor(indice / 12);
  const nuovoMese = (indice % 12) + 1;
  return scrivi(nuovoAnno, nuovoMese, Math.min(giorno, giorniNelMese(nuovoAnno, nuovoMese)));
}

function aggiungiGiorni(iso: string, giorni: number): string {
  const { anno, mese, giorno } = leggi(iso);
  const data = new Date(Date.UTC(anno, mese - 1, giorno + giorni));
  return scrivi(data.getUTCFullYear(), data.getUTCMonth() + 1, data.getUTCDate());
}

/**
 * L'occorrenza di indice `n` (0 = data di inizio), calcolata sempre dalla data di inizio come nel
 * backend (`CalendarioRicorrenza`): un 31 cade il 30 o il 28/29 nei mesi corti e poi torna al 31.
 */
export function occorrenza(inizio: string, frequenza: FrequenzaRicorrenza, intervallo: number, n: number): string {
  switch (frequenza) {
    case 'Settimanale':
      return aggiungiGiorni(inizio, 7 * intervallo * n);
    case 'Mensile':
      return aggiungiMesi(inizio, intervallo * n);
    case 'Annuale':
      return aggiungiMesi(inizio, 12 * intervallo * n);
  }
}

/** Le prime `quante` date dalla data di inizio, nei limiti di fine o numero di occorrenze. */
export function primeDate(regola: RegolaRicorrenza, quante = 3): string[] {
  const date: string[] = [];
  const limite = Math.min(quante, regola.numeroOccorrenze ?? quante);
  for (let n = 0; n < limite; n++) {
    const data = occorrenza(regola.dataInizio, regola.frequenza, regola.intervallo, n);
    if (regola.dataFine && data > regola.dataFine) {
      break;
    }
    date.push(data);
  }
  return date;
}

/**
 * Ripetizione in linguaggio naturale: "ogni mese il 5", "ogni 3 mesi", "ogni anno il 15/03",
 * "ogni 2 anni il 15/03", "ogni settimana", "ogni 2 settimane".
 */
export function testoRipetizione(regola: Pick<RegolaRicorrenza, 'frequenza' | 'intervallo' | 'dataInizio'>): string {
  const { mese, giorno } = leggi(regola.dataInizio);
  const n = regola.intervallo;
  switch (regola.frequenza) {
    case 'Settimanale':
      return n === 1 ? 'ogni settimana' : `ogni ${n} settimane`;
    case 'Mensile':
      return n === 1 ? `ogni mese il ${giorno}` : `ogni ${n} mesi`;
    case 'Annuale': {
      const data = `${String(giorno).padStart(2, '0')}/${String(mese).padStart(2, '0')}`;
      return n === 1 ? `ogni anno il ${data}` : `ogni ${n} anni il ${data}`;
    }
  }
}

/** Data ISO in formato italiano: "2027-03-05" → "05/03/2027". */
export function dataBreve(iso: string): string {
  const { anno, mese, giorno } = leggi(iso);
  return `${String(giorno).padStart(2, '0')}/${String(mese).padStart(2, '0')}/${anno}`;
}
