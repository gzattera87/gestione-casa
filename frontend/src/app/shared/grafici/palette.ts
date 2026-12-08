import type { TemaGrafico } from './tipi';

/**
 * Palette categoriale di riserva, in ordine fisso (mai ciclata a caso): validata per la
 * distinguibilità anche con daltonismo sulle coppie adiacenti, con un passo per il tema chiaro
 * e uno per lo scuro. Si usa solo per le serie senza un colore proprio.
 */
export const PALETTE_CHIARO = ['#257de0', '#f47230', '#00b894', '#f2a600', '#ee7fac', '#008a17', '#6a4ce2', '#ec4647'];
export const PALETTE_SCURO = ['#338ced', '#e76624', '#00a888', '#d28e05', '#e24d8b', '#0aac23', '#9887ef', '#eb6263'];

/** Colore della serie in posizione `indice` (oltre l'ottava si riparte: il chiamante limita le serie). */
export function coloreDiRiserva(indice: number, scuro: boolean): string {
  const palette = scuro ? PALETTE_SCURO : PALETTE_CHIARO;
  return palette[indice % palette.length] ?? palette[0]!;
}

const MEDIA_SCURO = '(prefers-color-scheme: dark)';
const MEDIA_MOVIMENTO = '(prefers-reduced-motion: reduce)';

/** Legge colori di testo e superficie dalle variabili CSS di Ionic (che seguono il tema di sistema). */
export function leggiTema(elemento: Element = document.documentElement): TemaGrafico {
  const stile = getComputedStyle(elemento);
  const variabile = (nome: string, riserva: string): string => stile.getPropertyValue(nome).trim() || riserva;
  const scuro = window.matchMedia(MEDIA_SCURO).matches;
  return {
    scuro,
    testo: variabile('--ion-text-color', scuro ? '#efefef' : '#191919'),
    testoSecondario: variabile('--ion-color-medium', scuro ? '#9c9c9c' : '#666666'),
    griglia: scuro ? 'rgba(255,255,255,0.10)' : 'rgba(0,0,0,0.08)',
    superficie:
      variabile('--ion-card-background', '') || variabile('--ion-background-color', scuro ? '#121212' : '#ffffff'),
    riduciMovimento: window.matchMedia(MEDIA_MOVIMENTO).matches,
  };
}

/** Avvisa quando cambiano tema o preferenza di movimento; restituisce la funzione per smettere. */
export function osservaTema(callback: () => void): () => void {
  const media = [window.matchMedia(MEDIA_SCURO), window.matchMedia(MEDIA_MOVIMENTO)];
  media.forEach((m) => m.addEventListener('change', callback));
  return () => media.forEach((m) => m.removeEventListener('change', callback));
}
