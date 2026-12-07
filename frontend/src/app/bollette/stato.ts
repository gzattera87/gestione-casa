import type { StatoBolletta } from '../core/modelli';

export const ETICHETTE_STATO: Record<StatoBolletta, string> = {
  DaPagare: 'Da pagare',
  InScadenza: 'In scadenza',
  Scaduta: 'Scaduta',
  Pagata: 'Pagata',
};

/** Colore Ionic del chip di stato. */
export const COLORE_STATO: Record<StatoBolletta, string> = {
  DaPagare: 'medium',
  InScadenza: 'warning',
  Scaduta: 'danger',
  Pagata: 'success',
};

/** Importo / consumo con 4 decimali, come il server; null senza consumo positivo o importo. */
export function costoUnitario(importo: number | null, consumo: number | null): number | null {
  if (importo === null || consumo === null || consumo <= 0) {
    return null;
  }
  return Math.round((importo / consumo) * 10_000) / 10_000;
}
