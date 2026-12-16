import { COLORE_TIPO_UTENZA, SIMBOLO_UNITA } from '../anagrafiche/utenze';
import type { EntrateAnno, SerieCostoUnitario, UnitaMisura, UtenzeAnno } from '../core/modelli';
import type { FormatoValori, SerieGrafico } from '../shared/grafici/tipi';

/** Categorie mostrate una per una nel grafico della spesa; le altre confluiscono in "Altro". */
export const MAX_CATEGORIE = 6;

const MESI_BREVI = ['gen', 'feb', 'mar', 'apr', 'mag', 'giu', 'lug', 'ago', 'set', 'ott', 'nov', 'dic'];

/** Variazione percentuale di `attuale` rispetto a `precedente`; null se il precedente è 0. */
export function variazionePercentuale(attuale: number, precedente: number): number | null {
  return precedente === 0 ? null : ((attuale - precedente) / precedente) * 100;
}

/** "+5,0%", "-12,3%", "0,0%". */
export function formattaVariazione(variazione: number): string {
  const arrotondata = Math.round(variazione * 10) / 10;
  const testo = Math.abs(arrotondata).toLocaleString('it-IT', { minimumFractionDigits: 1, maximumFractionDigits: 1 });
  return `${arrotondata > 0 ? '+' : arrotondata < 0 ? '-' : ''}${testo}%`;
}

/**
 * Serie impilate di spese o entrate mensili: una per ciascuna delle prime {@link MAX_CATEGORIE}
 * categorie dell'anno (già ordinate per totale dal server) e una "Altro" per le restanti.
 * Ogni serie ha 12 valori; il colore è quello della categoria, se impostato.
 */
export function serieCategorie(spese: EntrateAnno, massimo = MAX_CATEGORIE): SerieGrafico[] {
  const principali = spese.categorie.slice(0, massimo);
  const idPrincipali = new Set(principali.map((c) => c.id));

  const serie: SerieGrafico[] = principali.map((c) => ({
    nome: c.nome,
    colore: c.colore ?? undefined,
    valori: spese.mesi.map((m) => m.categorie.find((x) => x.categoriaId === c.id)?.importo ?? 0),
  }));

  if (principali.length < spese.categorie.length) {
    serie.push({
      nome: 'Altro',
      colore: COLORE_ALTRO,
      valori: spese.mesi.map((m) =>
        arrotonda(m.categorie.filter((x) => !idPrincipali.has(x.categoriaId)).reduce((s, x) => s + x.importo, 0)),
      ),
    });
  }
  return serie;
}

/** Colore neutro della serie "Altro": non è un'identità, quindi niente tinta della palette. */
export const COLORE_ALTRO = '#9E9E9E';

/** Serie impilate del costo utenze: una per utenza, colorata per tipo; i colori ripetuti passano alla palette. */
export function serieUtenze(utenze: UtenzeAnno): SerieGrafico[] {
  const usati = new Set<string>();
  return utenze.utenze.map((u) => {
    const colore = COLORE_TIPO_UTENZA[u.tipo];
    const libero = !usati.has(colore);
    usati.add(colore);
    return {
      nome: u.nome,
      colore: libero ? colore : undefined,
      valori: utenze.mesi.map((m) => m.utenze.find((x) => x.utenzaId === u.id)?.importo ?? 0),
    };
  });
}

/** Filtro per categoria di utenza: un id, null per "Senza categoria", oppure tutte. */
export type FiltroCategoria = number | null | 'tutte';

/**
 * Il costo utenze della sola categoria scelta: utenze, mesi e totali, anche dell'anno precedente
 * (che il server fornisce già aggregato per categoria). Con "tutte" o categoria assente restituisce i dati interi.
 */
export function filtraUtenze(utenze: UtenzeAnno, filtro: FiltroCategoria): UtenzeAnno {
  const categoria = utenze.categorie?.find((x) => x.id === filtro);
  if (!categoria) {
    return utenze;
  }
  const scelte = utenze.utenze.filter((u) => (u.categoriaUtenzaId ?? null) === filtro);
  const id = new Set(scelte.map((u) => u.id));
  return {
    ...utenze,
    utenze: scelte,
    mesi: utenze.mesi.map((m) => {
      const delMese = categoria.mesi.find((x) => x.mese === m.mese);
      return {
        mese: m.mese,
        totale: delMese?.totale ?? 0,
        totaleAnnoPrecedente: delMese?.totaleAnnoPrecedente ?? 0,
        utenze: m.utenze.filter((x) => id.has(x.utenzaId)),
      };
    }),
    totale: categoria.totale,
    totaleAnnoPrecedente: categoria.totaleAnnoPrecedente,
  };
}

/** Le serie del costo unitario delle sole utenze della categoria scelta. */
export function filtraCosti(serie: SerieCostoUnitario[], filtro: FiltroCategoria): SerieCostoUnitario[] {
  return filtro === 'tutte' ? serie : serie.filter((s) => (s.categoriaUtenzaId ?? null) === filtro);
}

/** Grafico del costo unitario per una unità di misura: asse X condiviso dalle serie. */
export interface GraficoCostoUnitario {
  unita: UnitaMisura;
  /** Es. "€/kWh". */
  etichettaUnita: string;
  /** Costo unitario a 4 decimali con l'unità: "0,2824 €/kWh". */
  formato: FormatoValori;
  /** Una per periodo, in ordine di fine periodo. */
  etichette: string[];
  /** Una per utenza; null dove l'utenza non ha una bolletta per quel periodo. */
  serie: SerieGrafico[];
}

/**
 * Raggruppa le serie del costo unitario per unità di misura (kWh, Smc...): due utenze
 * luce finiscono nello stesso grafico €/kWh, gas in un altro. Mai due unità sullo stesso asse.
 */
export function graficiCostoUnitario(serie: SerieCostoUnitario[]): GraficoCostoUnitario[] {
  const perUnita = new Map<UnitaMisura, SerieCostoUnitario[]>();
  for (const s of serie) {
    if (s.unitaMisura !== 'Nessuna' && s.punti.length > 0) {
      perUnita.set(s.unitaMisura, [...(perUnita.get(s.unitaMisura) ?? []), s]);
    }
  }

  return [...perUnita].map(([unita, gruppo]) => {
    // Periodi distinti di tutte le serie, ordinati per fine e poi per inizio.
    const periodi = new Map<string, { dal: string; al: string }>();
    gruppo
      .flatMap((s) => s.punti)
      .forEach((p) => periodi.set(`${p.periodoDal}|${p.periodoAl}`, { dal: p.periodoDal, al: p.periodoAl }));
    const chiavi = [...periodi].sort(([, a], [, b]) => a.al.localeCompare(b.al) || a.dal.localeCompare(b.dal));

    const usati = new Set<string>();
    return {
      unita,
      etichettaUnita: `€/${SIMBOLO_UNITA[unita]}`,
      formato: { decimali: 4, suffisso: `/${SIMBOLO_UNITA[unita]}` },
      etichette: chiavi.map(([, p]) => etichettaPeriodo(p.dal, p.al)),
      serie: gruppo.map((s) => {
        const colore = COLORE_TIPO_UTENZA[s.tipo];
        const libero = !usati.has(colore);
        usati.add(colore);
        const perPeriodo = new Map(s.punti.map((p) => [`${p.periodoDal}|${p.periodoAl}`, p.costoUnitario]));
        return {
          nome: s.nome,
          colore: libero ? colore : undefined,
          valori: chiavi.map(([chiave]) => perPeriodo.get(chiave) ?? null),
        };
      }),
    };
  });
}

/** "nov–dic 26" per un periodo su due mesi, "mar 27" per un mese solo, "dic 26–feb 27" a cavallo d'anno. */
export function etichettaPeriodo(dal: string, al: string): string {
  const [annoDal, meseDal] = dal.split('-').map(Number);
  const [annoAl, meseAl] = al.split('-').map(Number);
  const mese = (m: number): string => MESI_BREVI[m - 1] ?? '';
  const anno = (a: number): string => String(a % 100).padStart(2, '0');
  if (annoDal === annoAl && meseDal === meseAl) {
    return `${mese(meseAl)} ${anno(annoAl)}`;
  }
  if (annoDal === annoAl) {
    return `${mese(meseDal)}–${mese(meseAl)} ${anno(annoAl)}`;
  }
  return `${mese(meseDal)} ${anno(annoDal)}–${mese(meseAl)} ${anno(annoAl)}`;
}

/** Mese di indice massimo, per il riepilogo testuale; null se tutti zero. */
export function meseMassimo(valori: number[]): number | null {
  let indice: number | null = null;
  valori.forEach((v, i) => {
    if (v > 0 && (indice === null || v > (valori[indice] ?? 0))) {
      indice = i;
    }
  });
  return indice;
}

function arrotonda(valore: number): number {
  return Math.round(valore * 100) / 100;
}
