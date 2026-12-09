import type { TipoUtenza, Utenza } from '../../core/modelli';
import { leggiConsumo, leggiImporto } from '../../movimenti/importi';

/*
 * Estrazione euristica dei dati di una bolletta dal testo letto dal documento (PDF o OCR).
 * Funzioni pure, senza I/O: il testo non viene mai conservato. Strategia a etichette: meglio un
 * campo vuoto che un valore indovinato.
 */

export type Affidabilita = 'alta' | 'media';

export interface CampoLetto<T> {
  valore: T;
  affidabilita: Affidabilita;
}

/** Campi riconosciuti; `null` = non trovato (o scartato perché incoerente). Le date sono ISO (yyyy-MM-dd). */
export interface DatiLetti {
  numeroDocumento: CampoLetto<string> | null;
  dataEmissione: CampoLetto<string> | null;
  periodoDal: CampoLetto<string> | null;
  periodoAl: CampoLetto<string> | null;
  consumo: CampoLetto<number> | null;
  importo: CampoLetto<number> | null;
  dataScadenza: CampoLetto<string> | null;
}

export type NomeCampoLetto = keyof DatiLetti;

/** Numero di campi riconosciuti. */
export function contaCampiLetti(dati: DatiLetti): number {
  return Object.values(dati).filter((campo) => campo !== null).length;
}

const MESI: Record<string, number> = {
  gennaio: 1,
  gen: 1,
  febbraio: 2,
  feb: 2,
  marzo: 3,
  mar: 3,
  aprile: 4,
  apr: 4,
  maggio: 5,
  mag: 5,
  giugno: 6,
  giu: 6,
  luglio: 7,
  lug: 7,
  agosto: 8,
  ago: 8,
  settembre: 9,
  sett: 9,
  set: 9,
  ottobre: 10,
  ott: 10,
  novembre: 11,
  nov: 11,
  dicembre: 12,
  dic: 12,
};

const MESI_ALT = Object.keys(MESI)
  .sort((a, b) => b.length - a.length)
  .join('|');
const DATA_TESTO = `\\d{1,2}\\s+(?:${MESI_ALT})\\.?\\s+\\d{4}(?!\\d)`;
const DATA_NUMERICA = `\\d{1,2}[/\\-.]\\d{1,2}[/\\-.](?:\\d{4}|\\d{2})(?!\\d)`;
const DATA = `(?:${DATA_TESTO}|${DATA_NUMERICA})`;

const RE_DATA = new RegExp(DATA, 'gi');
const RE_DATA_TESTO = new RegExp(`^(\\d{1,2})\\s+(${MESI_ALT})\\.?\\s+(\\d{4})$`, 'i');
const RE_DATA_NUMERICA = /^(\d{1,2})[/\-.](\d{1,2})[/\-.](\d{4}|\d{2})$/;

/** Normalizza il testo grezzo: spazi, trattini e confusioni OCR tra lettere e cifre accanto a cifre. */
export function normalizzaTesto(testo: string): string {
  return (
    testo
      // Trattini e segno meno tipografici → '-' (gli spazi speciali sono già coperti da \s).
      .replace(/[\u2013\u2014\u2212]/g, '-')
      // Confusioni OCR accanto a cifre (senza lookbehind: non supportato da Safari < 16.4).
      .replace(/(^|[^A-Za-z])O(?=\d)/g, (_, prima: string) => `${prima}0`)
      .replace(/(\d)O(?![A-Za-z])/g, (_, cifra: string) => `${cifra}0`)
      .replace(/(^|[^A-Za-z])[lI](?=\d)/g, (_, prima: string) => `${prima}1`)
      .replace(/(\d)[lI](?![A-Za-z])/g, (_, cifra: string) => `${cifra}1`)
      .replace(/\s+/g, ' ')
      .trim()
  );
}

function dataIso(anno: number, mese: number, giorno: number): string | null {
  if (anno < 2000 || anno > 2100 || mese < 1 || mese > 12 || giorno < 1) {
    return null;
  }
  const giorniNelMese = new Date(Date.UTC(anno, mese, 0)).getUTCDate();
  if (giorno > giorniNelMese) {
    return null;
  }
  return `${anno}-${String(mese).padStart(2, '0')}-${String(giorno).padStart(2, '0')}`;
}

/** Data italiana ("20/01/2027", "20-1-27", "20.01.2027", "20 gennaio 2027") in formato ISO, oppure null. */
export function leggiData(testo: string): string | null {
  const t = testo.trim();
  const parole = RE_DATA_TESTO.exec(t);
  if (parole) {
    return dataIso(Number(parole[3]), MESI[parole[2].toLowerCase()], Number(parole[1]));
  }
  const numerica = RE_DATA_NUMERICA.exec(t);
  if (numerica) {
    const anno = numerica[3].length === 2 ? 2000 + Number(numerica[3]) : Number(numerica[3]);
    return dataIso(anno, Number(numerica[2]), Number(numerica[1]));
  }
  return null;
}

interface Trovato<T> {
  valore: T;
  inizio: number;
  fine: number;
}

/** Date valide che iniziano entro `finestra` caratteri da `da`, in ordine di apparizione. */
function dateDopo(testo: string, da: number, finestra: number): Trovato<string>[] {
  const risultati: Trovato<string>[] = [];
  const re = new RegExp(RE_DATA.source, 'gi');
  re.lastIndex = da;
  let m: RegExpExecArray | null;
  while ((m = re.exec(testo)) !== null && m.index <= da + finestra) {
    const iso = leggiData(m[0]);
    if (iso) {
      risultati.push({ valore: iso, inizio: m.index, fine: m.index + m[0].length });
    }
  }
  return risultati;
}

const RE_IMPORTO = new RegExp(
  '(-)?\\s*(?:€|eur(?:o)?\\b)\\s*(\\d{1,3}(?:\\.\\d{3})+(?:,\\d{1,2})?|\\d+(?:,\\d{1,2})?)' +
    '|(-)?\\s*(\\d{1,3}(?:\\.\\d{3})+,\\d{1,2}|\\d+,\\d{1,2})(?!\\d)',
  'gi',
);

/** Primo importo valido (max 2 decimali) che inizia entro `finestra` caratteri da `da`. */
function importoDopo(testo: string, da: number, finestra: number): Trovato<number> | null {
  const re = new RegExp(RE_IMPORTO.source, 'gi');
  re.lastIndex = da;
  let m: RegExpExecArray | null;
  while ((m = re.exec(testo)) !== null && m.index <= da + finestra) {
    const numero = leggiImporto(m[2] ?? m[4]);
    if (numero !== null) {
      const negativo = Boolean(m[1] ?? m[3]);
      return { valore: negativo ? -numero : numero, inizio: m.index, fine: m.index + m[0].length };
    }
  }
  return null;
}

const RE_CREDITO = /a\s+credito|rimborso|credito\s+a\s+(?:suo|vostro)\s+favore|a\s+(?:suo|vostro)\s+favore/i;

/** Etichette dell'importo totale, dalla più affidabile alla meno. */
const ETICHETTE_IMPORTO: { re: RegExp; affidabilita: Affidabilita }[] = [
  {
    re: /totale\s+(?:importo\s+)?da\s+pagare|importo\s+da\s+pagare|totale\s+(?:bolletta|fattura|documento)|(?:importo|totale)\s+a\s+credito|credito\s+a\s+(?:suo|vostro)\s+favore/gi,
    affidabilita: 'alta',
  },
  { re: /da\s+pagare|importo\s+totale|totale\s+complessivo|totale\s+dovuto/gi, affidabilita: 'media' },
];

function estraiImporto(testo: string): CampoLetto<number> | null {
  for (const { re, affidabilita } of ETICHETTE_IMPORTO) {
    for (const m of testo.matchAll(re)) {
      const fineEtichetta = m.index + m[0].length;
      const trovato = importoDopo(testo, fineEtichetta, 60);
      if (!trovato) {
        continue;
      }
      const contesto = testo.slice(Math.max(0, m.index - 20), trovato.fine + 25);
      const aCredito = trovato.valore < 0 || RE_CREDITO.test(contesto);
      return { valore: aCredito ? -Math.abs(trovato.valore) : trovato.valore, affidabilita };
    }
  }
  return null;
}

function estraiDataConEtichetta(
  testo: string,
  etichette: { re: RegExp; affidabilita: Affidabilita }[],
): CampoLetto<string> | null {
  for (const { re, affidabilita } of etichette) {
    for (const m of testo.matchAll(re)) {
      const [data] = dateDopo(testo, m.index + m[0].length, 40);
      if (data) {
        return { valore: data.valore, affidabilita };
      }
    }
  }
  return null;
}

function estraiScadenza(testo: string): CampoLetto<string> | null {
  return estraiDataConEtichetta(testo, [
    { re: /scadenza|da\s+pagare\s+entro|pagamento\s+entro|pagare\s+entro/gi, affidabilita: 'alta' },
    { re: /entro\s+il/gi, affidabilita: 'media' },
  ]);
}

function estraiEmissione(testo: string): CampoLetto<string> | null {
  return estraiDataConEtichetta(testo, [
    {
      re: /data\s+(?:di\s+)?emissione|emess[ao]\s+il|data\s+(?:della\s+)?(?:fattura|bolletta|documento)/gi,
      affidabilita: 'alta',
    },
  ]);
}

function estraiPeriodo(testo: string): { dal: CampoLetto<string>; al: CampoLetto<string> } | null {
  const candidati: { re: RegExp; affidabilita: Affidabilita }[] = [
    { re: /period\w*/gi, affidabilita: 'alta' },
    { re: /\bdal\b/gi, affidabilita: 'media' },
  ];
  for (const { re, affidabilita } of candidati) {
    for (const m of testo.matchAll(re)) {
      const fineEtichetta = m.index + m[0].length;
      const [prima] = dateDopo(testo, fineEtichetta, 60);
      if (!prima) {
        continue;
      }
      const [seconda] = dateDopo(testo, prima.fine, 20);
      if (!seconda || seconda.valore < prima.valore) {
        continue;
      }
      // "dal ... al ..." preceduto da un'etichetta di periodo è più affidabile.
      const vicinoAPeriodo = /period|fatturazione|competenza|riferimento/i.test(
        testo.slice(Math.max(0, m.index - 60), prima.inizio),
      );
      const livello: Affidabilita = vicinoAPeriodo ? 'alta' : affidabilita;
      return {
        dal: { valore: prima.valore, affidabilita: livello },
        al: { valore: seconda.valore, affidabilita: livello },
      };
    }
  }
  return null;
}

const RE_NUMERO_DOCUMENTO =
  /(?:(?:fattura|bolletta|documento)\s*(?:n[°º.]|nr\.?|n\b\.?|num(?:ero)?\.?)|numero\s+(?:documento|fattura|bolletta))\s*[:.]?\s*([A-Z0-9][A-Z0-9/\-.]*)/gi;

function estraiNumeroDocumento(testo: string): CampoLetto<string> | null {
  for (const m of testo.matchAll(RE_NUMERO_DOCUMENTO)) {
    const valore = m[1].replace(/[/\-.]+$/, '');
    if (/\d/.test(valore) && valore.length >= 3 && valore.length <= 40) {
      return { valore, affidabilita: 'alta' };
    }
  }
  return null;
}

const RE_CONSUMO = /(\d{1,3}(?:\.\d{3})+(?:,\d{1,3})?|\d+(?:,\d{1,3})?)\s*(?:kwh|smc|mc|m3|m³|gb)(?![a-z0-9])/gi;

function estraiConsumo(testo: string): CampoLetto<number> | null {
  const valori = [...testo.matchAll(RE_CONSUMO)]
    .map((m) => ({ valore: leggiConsumo(m[1]), posizione: m.index }))
    .filter((c): c is { valore: number; posizione: number } => c.valore !== null);
  if (valori.length === 0) {
    return null;
  }
  const etichette = [...testo.matchAll(/consum\w*/gi)].map((m) => m.index + m[0].length);
  let migliore: { valore: number; distanza: number } | null = null;
  for (const c of valori) {
    for (const fine of etichette) {
      const distanza = c.posizione - fine;
      if (distanza >= 0 && distanza <= 80 && (!migliore || distanza < migliore.distanza)) {
        migliore = { valore: c.valore, distanza };
      }
    }
  }
  if (migliore) {
    return { valore: migliore.valore, affidabilita: 'alta' };
  }
  // Senza etichetta si accetta solo un valore non ambiguo.
  return valori.length === 1 ? { valore: valori[0].valore, affidabilita: 'media' } : null;
}

function giorniTra(daIso: string, aIso: string): number {
  return (Date.parse(aIso) - Date.parse(daIso)) / 86_400_000;
}

/** Estrae dal testo i campi riconoscibili, scartando i valori incoerenti. */
export function estraiDatiBolletta(testoGrezzo: string): DatiLetti {
  const testo = normalizzaTesto(testoGrezzo);
  const periodo = estraiPeriodo(testo);
  const importo = estraiImporto(testo);
  const emissione = estraiEmissione(testo);
  let scadenza = estraiScadenza(testo);

  if (scadenza && emissione && giorniTra(emissione.valore, scadenza.valore) < -365) {
    scadenza = null;
  }

  return {
    numeroDocumento: estraiNumeroDocumento(testo),
    dataEmissione: emissione,
    periodoDal: periodo?.dal ?? null,
    periodoAl: periodo?.al ?? null,
    consumo: estraiConsumo(testo),
    importo: importo && importo.valore !== 0 ? importo : null,
    dataScadenza: scadenza,
  };
}

// ---------------------------------------------------------------------------------------------
// Utenza suggerita
// ---------------------------------------------------------------------------------------------

function senzaAccenti(testo: string): string {
  return testo
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase();
}

const PAROLE_CHIAVE_TIPO: Partial<Record<TipoUtenza, RegExp>> = {
  Luce: /\bkwh\b|energia elettrica|\bpod\b/,
  Gas: /\bsmc\b|\bgas\b|\bpdr\b/,
  Acqua: /servizio idrico|\bacqua\b|\bidric\w*/,
  Internet: /\bfibra\b|\binternet\b|\badsl\b|\bftth\b/,
  Telefono: /\btelefon\w*|\bmobile\b/,
  Rifiuti: /\btari\b|\brifiuti\b/,
  Condominio: /\bcondomini\w*/,
};

function tipiRiconosciuti(testo: string): TipoUtenza[] {
  return (Object.entries(PAROLE_CHIAVE_TIPO) as [TipoUtenza, RegExp][])
    .filter(([, re]) => re.test(testo))
    .map(([tipo]) => tipo);
}

/**
 * Utenza attiva che corrisponde al documento, solo se la corrispondenza è univoca: prima per
 * fornitore o codice di fornitura, poi (a parità) per tipo; senza fornitore noto, per tipo.
 */
export function suggerisciUtenza(testoGrezzo: string, utenze: Utenza[]): Utenza | null {
  const testo = senzaAccenti(normalizzaTesto(testoGrezzo));
  const compatto = testo.replace(/\s+/g, '');
  const attive = utenze.filter((u) => u.attiva);

  const perFornitore = attive.filter((u) => {
    const fornitore = u.fornitoreNome ? senzaAccenti(u.fornitoreNome).trim() : '';
    const codice = u.codiceFornitura ? senzaAccenti(u.codiceFornitura).replace(/\s+/g, '') : '';
    return (fornitore.length >= 3 && testo.includes(fornitore)) || (codice.length >= 5 && compatto.includes(codice));
  });

  const tipi = tipiRiconosciuti(testo);
  const perTipo = (elenco: Utenza[]): Utenza[] => (tipi.length === 1 ? elenco.filter((u) => u.tipo === tipi[0]) : []);

  if (perFornitore.length === 1) {
    return perFornitore[0];
  }
  if (perFornitore.length > 1) {
    const ristrette = perTipo(perFornitore);
    return ristrette.length === 1 ? ristrette[0] : null;
  }
  const soloTipo = perTipo(attive);
  return soloTipo.length === 1 ? soloTipo[0] : null;
}
