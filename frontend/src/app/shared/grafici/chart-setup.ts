import { InjectionToken } from '@angular/core';
import {
  BarController,
  BarElement,
  CategoryScale,
  Chart,
  Filler,
  Legend,
  LineController,
  LineElement,
  LinearScale,
  PointElement,
  Tooltip,
} from 'chart.js';

import type { ConfigurazioneGrafico } from './config-barre';

// Solo i componenti usati dai grafici dell'app (non `registerables`): il resto resta fuori dal bundle.
Chart.register(
  BarController,
  BarElement,
  LineController,
  LineElement,
  PointElement,
  CategoryScale,
  LinearScale,
  Legend,
  Tooltip,
  Filler,
);

/** Quel che i componenti usano di un grafico creato: sostituirne dati e opzioni, aggiornarlo, distruggerlo. */
export interface IstanzaGrafico {
  data: ConfigurazioneGrafico['data'];
  options: ConfigurazioneGrafico['options'];
  update(): void;
  destroy(): void;
}

export type CreaGrafico = (canvas: HTMLCanvasElement, configurazione: ConfigurazioneGrafico) => IstanzaGrafico;

/** Fabbrica dei grafici: in produzione Chart.js, nei test un sostituto (jsdom non disegna su canvas). */
export const CREA_GRAFICO = new InjectionToken<CreaGrafico>('CREA_GRAFICO', {
  providedIn: 'root',
  factory: () => (canvas, configurazione) => new Chart(canvas, configurazione),
});
