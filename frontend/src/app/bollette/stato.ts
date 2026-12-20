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

/**
 * Importo del movimento di pagamento, come il server: una quota di conguaglio positiva e minore
 * dell'importo si sottrae; in ogni altro caso vale l'importo assoluto.
 */
export function importoMovimento(bolletta: { importo: number; quotaConguaglio?: number | null }): number {
  const quota = bolletta.quotaConguaglio;
  if (quota != null && quota > 0 && quota < bolletta.importo) {
    return Math.round((bolletta.importo - quota) * 100) / 100;
  }
  return Math.abs(bolletta.importo);
}
