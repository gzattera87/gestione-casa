import { configBarre } from './config-barre';
import { configLinee } from './config-linee';
import { PALETTE_CHIARO } from './palette';
import type { TemaGrafico } from './tipi';

const TEMA: TemaGrafico = {
  scuro: false,
  testo: '#191919',
  testoSecondario: '#666666',
  griglia: '#eeeeee',
  superficie: '#ffffff',
  riduciMovimento: false,
};

const MESI = ['gen', 'feb', 'mar', 'apr', 'mag', 'giu', 'lug', 'ago', 'set', 'ott', 'nov', 'dic'];
const dodici = (v: number) => Array.from({ length: 12 }, () => v);

// Le callback di Chart.js si invocano con un contesto: nei test basta la parte letta.
type Callback = (...argomenti: unknown[]) => unknown;
const chiama = (f: unknown, ...argomenti: unknown[]) => (f as Callback)(...argomenti);

describe('configBarre', () => {
  const config = configBarre(
    {
      etichette: MESI,
      serie: [
        { nome: 'Spesa alimentare', valori: dodici(300), colore: '#EF6C00' },
        { nome: 'Utenze', valori: dodici(58.33) },
      ],
      confronto: { nome: '2026', valori: dodici(380) },
    },
    TEMA,
  );
  const datasets = config.data.datasets;

  it('ha 12 etichette e una dataset impilata per serie', () => {
    expect(config.data.labels).toHaveLength(12);
    expect(datasets.filter((d) => d.type === 'bar').map((d) => d.stack)).toEqual(['valori', 'valori']);
  });

  it('rispetta il colore della categoria e usa la palette per le altre', () => {
    expect(datasets[0]!.backgroundColor).toBe('#EF6C00');
    expect(datasets[1]!.backgroundColor).toBe(PALETTE_CHIARO[1]);
  });

  it('aggiunge il confronto come linea tratteggiata neutra', () => {
    const confronto = datasets[2]!;
    expect(confronto.type).toBe('line');
    expect(confronto.label).toBe('2026');
    expect(confronto.borderColor).toBe(TEMA.testoSecondario);
  });

  it('senza confronto ha solo le barre; con una serie sola niente legenda', () => {
    const sola = configBarre({ etichette: MESI, serie: [{ nome: 'Utenze', valori: dodici(1) }] }, TEMA);
    expect(sola.data.datasets).toHaveLength(1);
    expect(sola.options!.plugins!.legend!.display).toBe(false);
    expect(config.options!.plugins!.legend!.display).toBe(true);
  });

  it('formatta il tooltip in euro all italiana', () => {
    const etichetta = chiama(config.options!.plugins!.tooltip!.callbacks!.label, {
      dataset: { label: 'Luce' },
      raw: 58.33,
    });
    expect(etichetta).toBe('Luce: 58,33 €');
  });

  it('nel tooltip somma le serie impilate', () => {
    const voci = [
      { dataset: { stack: 'valori' }, raw: 300 },
      { dataset: { stack: 'valori' }, raw: 58.33 },
      { dataset: { stack: 'confronto' }, raw: 380 },
    ];
    expect(chiama(config.options!.plugins!.tooltip!.callbacks!.footer, voci)).toBe('Totale: 358,33 €');
  });

  it('riduce i mesi all iniziale sotto i 400 px', () => {
    const callback = config.options!.scales!['x']!.ticks!.callback as Callback;
    expect(callback.call({ chart: { width: 360 } }, 0, 0)).toBe('G');
    expect(callback.call({ chart: { width: 800 } }, 0, 0)).toBe('gen');
  });

  it('senza animazioni con la riduzione del movimento', () => {
    const fermo = configBarre({ etichette: MESI, serie: [] }, { ...TEMA, riduciMovimento: true });
    expect(fermo.options!.animation).toBe(false);
  });
});

describe('configLinee', () => {
  const config = configLinee(
    {
      etichette: ['set–ott 26', 'nov–dic 26', 'gen–feb 27'],
      serie: [
        { nome: 'Luce casa', valori: [0.3, 0.2824, 0.275], colore: '#F9A825' },
        { nome: 'Luce box', valori: [null, 0.31, 0.29] },
      ],
      formato: { decimali: 4, suffisso: '/kWh' },
    },
    TEMA,
  );

  it('ha una linea per serie con le etichette dei periodi', () => {
    expect(config.data.labels).toEqual(['set–ott 26', 'nov–dic 26', 'gen–feb 27']);
    expect(config.data.datasets.map((d) => d.label)).toEqual(['Luce casa', 'Luce box']);
    expect(config.data.datasets[1]!.data).toEqual([null, 0.31, 0.29]);
    expect(config.data.datasets[1]!.borderColor).toBe(PALETTE_CHIARO[1]);
  });

  it('formatta il costo unitario a 4 decimali con l unità', () => {
    const etichetta = chiama(config.options!.plugins!.tooltip!.callbacks!.label, {
      dataset: { label: 'Luce casa' },
      raw: 0.2824,
    });
    expect(etichetta).toBe('Luce casa: 0,2824 €/kWh');
  });

  it('salta i punti mancanti nel tooltip', () => {
    const filtro = config.options!.plugins!.tooltip!.filter as Callback;
    expect(filtro({ raw: null })).toBe(false);
    expect(filtro({ raw: 0.31 })).toBe(true);
  });
});
