/**
 * Interpreta un importo scritto all'italiana: "45,30", "1.250,50", "1250", "€ 12,5".
 * Accetta anche il punto decimale se è l'unico separatore ("45.30").
 * Restituisce null se il testo non è un importo positivo con al massimo due decimali.
 */
export function leggiImporto(testo: string | number | null | undefined): number | null {
  if (typeof testo === 'number') {
    return Number.isFinite(testo) && testo > 0 && Math.round(testo * 100) === testo * 100 ? testo : null;
  }
  if (!testo) {
    return null;
  }

  let normalizzato = testo.replace(/[€\s]/g, '');
  if (normalizzato.includes(',')) {
    // Virgola decimale: i punti sono separatori delle migliaia.
    normalizzato = normalizzato.replace(/\./g, '').replace(',', '.');
  } else if ((normalizzato.match(/\./g) ?? []).length > 1 || /^\d{1,3}(\.\d{3})+$/.test(normalizzato)) {
    // "1.250" o "1.250.000": punti delle migliaia.
    normalizzato = normalizzato.replace(/\./g, '');
  }

  if (!/^\d+(\.\d{1,2})?$/.test(normalizzato)) {
    return null;
  }
  const valore = Number(normalizzato);
  return valore > 0 ? valore : null;
}

/** Testo da mostrare nel campo importo in modifica: "1250.5" → "1250,50". */
export function scriviImporto(valore: number): string {
  return valore.toFixed(2).replace('.', ',');
}

/** Data locale di oggi in formato ISO (yyyy-MM-dd). */
export function oggiIso(adesso: Date = new Date()): string {
  const mm = String(adesso.getMonth() + 1).padStart(2, '0');
  const gg = String(adesso.getDate()).padStart(2, '0');
  return `${adesso.getFullYear()}-${mm}-${gg}`;
}
