import { DestroyRef, type ElementRef, type Signal, afterNextRender, effect, inject, signal } from '@angular/core';

import { CREA_GRAFICO, type IstanzaGrafico } from './chart-setup';
import type { ConfigurazioneGrafico } from './config-barre';
import { leggiTema, osservaTema } from './palette';
import type { TemaGrafico } from './tipi';

/**
 * Collega un canvas a un grafico: lo crea dopo il primo render, lo aggiorna quando cambiano
 * gli input letti da `configura` o il tema di sistema, lo distrugge con il componente.
 * Va chiamata nel costruttore (contesto di injection).
 */
export function collegaGrafico(
  canvas: Signal<ElementRef<HTMLCanvasElement>>,
  configura: (tema: TemaGrafico) => ConfigurazioneGrafico,
): void {
  const crea = inject(CREA_GRAFICO);
  const tema = signal(leggiTema());
  let istanza: IstanzaGrafico | null = null;

  const smetti = osservaTema(() => tema.set(leggiTema()));

  afterNextRender(() => {
    istanza = crea(canvas().nativeElement, configura(tema()));
  });

  effect(() => {
    const configurazione = configura(tema());
    if (istanza) {
      istanza.data = configurazione.data;
      istanza.options = configurazione.options;
      istanza.update();
    }
  });

  inject(DestroyRef).onDestroy(() => {
    smetti();
    istanza?.destroy();
    istanza = null;
  });
}
