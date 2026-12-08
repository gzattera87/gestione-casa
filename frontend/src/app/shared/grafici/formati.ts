import type { FormatoValori } from './tipi';

const MESI = ['gen', 'feb', 'mar', 'apr', 'mag', 'giu', 'lug', 'ago', 'set', 'ott', 'nov', 'dic'];

/** Etichette dei 12 mesi: "gen", "feb"... */
export const ETICHETTE_MESI = MESI;

/** Sotto questa larghezza (px) le etichette dei mesi si riducono all'iniziale. */
export const LARGHEZZA_COMPATTA = 400;

/** "gen" → "G": per gli schermi stretti. */
export function etichettaCompatta(etichetta: string): string {
  return etichetta.charAt(0).toUpperCase();
}

/** "58,33 €", "1.234,50 €", "0,2824 €/kWh". */
export function formattaValore(valore: number, formato: FormatoValori = { decimali: 2 }): string {
  const numero = valore.toLocaleString('it-IT', {
    minimumFractionDigits: formato.decimali,
    maximumFractionDigits: formato.decimali,
  });
  return `${numero} €${formato.suffisso ?? ''}`;
}

/** Tick dell'asse Y: senza decimali per gli importi ("1.200 €"), con 2 per i costi unitari. */
export function formattaTick(valore: number, formato: FormatoValori = { decimali: 2 }): string {
  const decimali = formato.decimali > 2 ? 2 : 0;
  return formattaValore(valore, { ...formato, decimali });
}
