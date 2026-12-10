import type { ModalitaPagamento } from '../core/modelli';
import { leggiImporto } from '../movimenti/importi';

/** Valore del select "Pagato da" per le spese pagate con soldi comuni (nessun pagatore). */
export const SOLDI_COMUNI = 0;

/**
 * Pagatore proposto per un'uscita: il titolare della modalità o, se non ne ha, l'unico intestatario
 * del conto collegato, purché sia un membro attuale; altrimenti soldi comuni (stessa regola del server,
 * RipartizioneMovimenti.PropostaAsync).
 */
export function propostaPagatore(modalita: ModalitaPagamento | undefined, membri: readonly number[]): number {
  const proposto = modalita?.titolareUtenteId ?? modalita?.intestatarioUnicoContoId;
  return proposto != null && membri.includes(proposto) ? proposto : SOLDI_COMUNI;
}

/** Importo di una quota personalizzata: vuoto o zero → 0, altrimenti un importo valido o null. */
export function leggiQuota(testo: string | null | undefined): number | null {
  const pulito = (testo ?? '').trim();
  if (pulito === '' || /^0+([.,]0{1,2})?$/.test(pulito)) {
    return 0;
  }
  return leggiImporto(pulito);
}

/** Euro → centesimi interi, senza errori di virgola mobile. */
export const centesimi = (euro: number): number => Math.round(euro * 100);

/**
 * Divide il residuo (in centesimi, positivo) in parti uguali tra i membri ancora senza quota, o
 * tra tutti se ognuno ne ha già una. I centesimi avanzati vanno ai primi in elenco.
 * Restituisce le nuove quote in euro, nello stesso ordine.
 */
export function dividiResto(quote: readonly number[], residuo: number): number[] {
  if (residuo <= 0 || quote.length === 0) {
    return [...quote];
  }
  const vuote = quote.map((q, i) => (q === 0 ? i : -1)).filter((i) => i >= 0);
  const destinatari = vuote.length > 0 ? vuote : quote.map((_, i) => i);
  const base = Math.floor(residuo / destinatari.length);
  const avanzo = residuo % destinatari.length;

  const risultato = quote.map(centesimi);
  destinatari.forEach((indice, n) => {
    risultato[indice] += base + (n < avanzo ? 1 : 0);
  });
  return risultato.map((c) => c / 100);
}
