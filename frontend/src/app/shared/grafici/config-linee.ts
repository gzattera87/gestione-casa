import type { ChartDataset, TooltipItem } from 'chart.js';

import type { ConfigurazioneGrafico } from './config-barre';
import { formattaTick, formattaValore } from './formati';
import { coloreDiRiserva } from './palette';
import type { FormatoValori, SerieGrafico, TemaGrafico } from './tipi';

/** Dati di un grafico a linee su un asse a categorie (es. i periodi delle bollette). */
export interface DatiLinee {
  etichette: string[];
  /** Una linea per serie; i valori null sono scavalcati. */
  serie: SerieGrafico[];
  formato?: FormatoValori;
}

/** Configurazione Chart.js di un grafico a linee con punti, una linea per serie. */
export function configLinee(dati: DatiLinee, tema: TemaGrafico): ConfigurazioneGrafico {
  const formato = dati.formato ?? { decimali: 2 };

  const datasets: ChartDataset<'line', (number | null)[]>[] = dati.serie.map((s, i) => {
    const colore = s.colore ?? coloreDiRiserva(i, tema.scuro);
    return {
      type: 'line',
      label: s.nome,
      data: s.valori,
      borderColor: colore,
      backgroundColor: colore,
      borderWidth: 2,
      pointRadius: 4,
      pointHoverRadius: 6,
      // Anello della superficie attorno ai punti, che si sovrappongono tra serie.
      pointBorderColor: tema.superficie,
      pointBorderWidth: 2,
      spanGaps: true,
      tension: 0,
      fill: false,
    };
  });

  return {
    type: 'line',
    data: { labels: dati.etichette, datasets },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      animation: tema.riduciMovimento ? false : { duration: 300 },
      interaction: { mode: 'index', intersect: false },
      scales: {
        x: {
          grid: { display: false },
          border: { color: tema.griglia },
          ticks: { color: tema.testoSecondario, maxRotation: 0, autoSkip: true, autoSkipPadding: 8 },
        },
        y: {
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
        legend: {
          display: dati.serie.length >= 2,
          position: 'bottom',
          labels: { color: tema.testo, boxWidth: 12, boxHeight: 12, usePointStyle: true, pointStyle: 'circle' },
        },
        tooltip: {
          filter: (voce: TooltipItem<'bar' | 'line'>) => voce.raw !== null,
          callbacks: {
            label: (voce: TooltipItem<'bar' | 'line'>) =>
              `${voce.dataset.label ?? ''}: ${formattaValore(Number(voce.raw), formato)}`,
          },
        },
      },
    },
  };
}
