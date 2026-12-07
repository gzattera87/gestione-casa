/**
 * Porta un numero scritto all'italiana in formato JavaScript: "1.250,50" → "1250.50",
 * "€ 12,5" → "12.5". Accetta anche il punto decimale se è l'unico separatore ("45.30").
 */
function normalizza(testo: string): string {
  let normalizzato = testo.replace(/[€\s]/g, '');
  if (normalizzato.includes(',')) {
    // Virgola decimale: i punti sono separatori delle migliaia.
    normalizzato = normalizzato.replace(/\./g, '').replace(',', '.');
  } else if ((normalizzato.match(/\./g) ?? []).length > 1 || /^\d{1,3}(\.\d{3})+$/.test(normalizzato)) {
    // "1.250" o "1.250.000": punti delle migliaia.
    normalizzato = normalizzato.replace(/\./g, '');
  }
  return normalizzato;
}

/** Numero non negativo normalizzato con al massimo 2 (importi) o 3 (consumi) decimali. */
const FORMATO_DECIMALI: Record<2 | 3, RegExp> = {
  2: /^\d+(\.\d{1,2})?$/,
  3: /^\d+(\.\d{1,3})?$/,
};

/** Numero non negativo con al massimo `decimali` cifre decimali, oppure null. */
function leggiNonNegativo(testo: string | number | null | undefined, decimali: 2 | 3): number | null {
  if (typeof testo === 'number') {
    const fattore = 10 ** decimali;
    return Number.isFinite(testo) && testo >= 0 && Math.round(testo * fattore) === testo * fattore ? testo : null;
  }
  if (!testo) {
    return null;
  }
  const normalizzato = normalizza(testo);
  return FORMATO_DECIMALI[decimali].test(normalizzato) ? Number(normalizzato) : null;
}

/**
 * Interpreta un importo scritto all'italiana: "45,30", "1.250,50", "1250", "€ 12,5".
 * Accetta anche il punto decimale se è l'unico separatore ("45.30").
 * Restituisce null se il testo non è un importo positivo con al massimo due decimali.
 */
export function leggiImporto(testo: string | number | null | undefined): number | null {
  const valore = leggiNonNegativo(testo, 2);
  return valore !== null && valore > 0 ? valore : null;
}

/**
 * Come {@link leggiImporto} ma ammette il segno meno (es. conguaglio a credito di una bolletta):
 * "-35,20" → -35.2. Zero non è valido.
 */
export function leggiImportoConSegno(testo: string | number | null | undefined): number | null {
  if (typeof testo === 'number') {
    return leggiImporto(Math.abs(testo)) === null ? null : testo;
  }
  const pulito = (testo ?? '').trim();
  const negativo = /^[-−]/.test(pulito);
  const valore = leggiImporto(negativo ? pulito.slice(1) : pulito);
  return valore === null ? null : negativo ? -valore : valore;
}

/** Consumo di una bolletta: non negativo, al massimo tre decimali ("420", "1.250,5"). Vuoto o non valido → null. */
export function leggiConsumo(testo: string | number | null | undefined): number | null {
  return leggiNonNegativo(testo, 3);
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
