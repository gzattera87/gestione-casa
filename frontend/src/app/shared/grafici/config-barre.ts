import type { ChartConfiguration, ChartDataset, Scale, TooltipItem } from 'chart.js';

import { LARGHEZZA_COMPATTA, etichettaCompatta, formattaTick, formattaValore } from './formati';
import { coloreDiRiserva } from './palette';
import type { FormatoValori, SerieGrafico, TemaGrafico } from './tipi';

export type ConfigurazioneGrafico = ChartConfiguration<'bar' | 'line', (number | null)[], string>;

/** Dati di un grafico a barre impilate per etichetta (di solito i 12 mesi). */
export interface DatiBarre {
  etichette: string[];
  serie: SerieGrafico[];
  /** Serie di confronto (es. anno precedente), disegnata come linea tratteggiata neutra sopra le barre. */
  confronto?: { nome: string; valori: number[] };
  formato?: FormatoValori;
}

/** Spazio tra i segmenti impilati, nel colore della superficie. */
const SPAZIO_SEGMENTI = 2;
const RAGGIO_BARRE = 4;
/** Raggio dei punti: 8 px di diametro, il minimo per vederli e toccarli. */
const RAGGIO_PUNTI = 4;

/** Configurazione Chart.js di un grafico a barre impilate, con eventuale linea di confronto. */
export function configBarre(dati: DatiBarre, tema: TemaGrafico): ConfigurazioneGrafico {
  const formato = dati.formato ?? { decimali: 2 };
  const ultima = dati.serie.length - 1;

  const barre: ChartDataset<'bar', (number | null)[]>[] = dati.serie.map((s, i) => ({
    type: 'bar',
    label: s.nome,
    data: s.valori,
    backgroundColor: s.colore ?? coloreDiRiserva(i, tema.scuro),
    borderColor: tema.superficie,
    borderWidth: { top: SPAZIO_SEGMENTI },
    // Solo l'estremo superiore della pila è arrotondato.
    borderRadius: i === ultima ? { topLeft: RAGGIO_BARRE, topRight: RAGGIO_BARRE } : 0,
    borderSkipped: 'start',
    stack: 'valori',
    order: 1,
    maxBarThickness: 28,
  }));

  const datasets: ChartDataset<'bar' | 'line', (number | null)[]>[] = [...barre];
  if (dati.confronto) {
    datasets.push({
      type: 'line',
      label: dati.confronto.nome,
      data: dati.confronto.valori,
      borderColor: tema.testoSecondario,
      backgroundColor: tema.testoSecondario,
      borderWidth: 2,
      borderDash: [4, 4],
      pointRadius: RAGGIO_PUNTI,
      pointHoverRadius: RAGGIO_PUNTI + 2,
      pointBorderColor: tema.superficie,
      pointBorderWidth: 2,
      stack: 'confronto',
      order: 0,
      fill: false,
    });
  }

  const serieTotali = datasets.length;

  return {
    type: 'bar',
    data: { labels: dati.etichette, datasets },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      animation: tema.riduciMovimento ? false : { duration: 300 },
      interaction: { mode: 'index', intersect: false },
      scales: {
        x: {
          stacked: true,
          grid: { display: false },
          border: { color: tema.griglia },
          ticks: {
            color: tema.testoSecondario,
            autoSkip: false,
            maxRotation: 0,
            callback(this: Scale, _valore: string | number, indice: number): string {
              const etichetta = dati.etichette[indice] ?? '';
              return this.chart.width < LARGHEZZA_COMPATTA ? etichettaCompatta(etichetta) : etichetta;
            },
          },
        },
        y: {
          stacked: true,
          beginAtZero: true,
          grid: { color: tema.griglia },
          border: { display: false },
          ticks: {
            color: tema.testoSecondario,
            maxTicksLimit: 5,
            callback: (valore: string | number) => formattaTick(Number(valore), formato),
          },
        },
      },
      plugins: {
        // Con una sola serie il titolo della sezione basta; da due in su la legenda è obbligatoria.
        legend: {
          display: serieTotali >= 2,
          position: 'bottom',
          labels: { color: tema.testo, boxWidth: 12, boxHeight: 12, usePointStyle: true, pointStyle: 'rectRounded' },
        },
        tooltip: {
          filter: (voce: TooltipItem<'bar' | 'line'>) => voce.raw !== null && voce.raw !== 0,
          callbacks: {
            label: (voce: TooltipItem<'bar' | 'line'>) =>
              `${voce.dataset.label ?? ''}: ${formattaValore(Number(voce.raw), formato)}`,
            footer: (voci: TooltipItem<'bar' | 'line'>[]) => {
              const impilate = voci.filter((v) => v.dataset.stack === 'valori');
              return dati.serie.length > 1 && impilate.length > 1
                ? `Totale: ${formattaValore(
                    impilate.reduce((s, v) => s + Number(v.raw), 0),
                    formato,
                  )}`
                : '';
            },
          },
        },
      },
    },
  };
}
