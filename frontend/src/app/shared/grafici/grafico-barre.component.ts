import { ChangeDetectionStrategy, Component, type ElementRef, computed, input, viewChild } from '@angular/core';

import { collegaGrafico } from './collega-grafico';
import { configBarre } from './config-barre';
import { TabellaDatiComponent } from './tabella-dati.component';
import type { FormatoValori, SerieGrafico } from './tipi';

/** Barre impilate per etichetta (es. mesi), con un'eventuale linea di confronto. */
@Component({
  selector: 'app-grafico-barre',
  template: `
    <div class="area" [style.height.px]="altezza()">
      <canvas #canvas role="img" [attr.aria-label]="descrizione()"></canvas>
    </div>
    <app-tabella-dati
      [didascalia]="descrizione()"
      [intestazione]="intestazione()"
      [etichette]="etichette()"
      [serie]="serieTabella()"
      [formato]="formato()"
    ></app-tabella-dati>
  `,
  styles: `
    :host {
      display: block;
      position: relative;
    }
    .area {
      position: relative;
    }
  `,
  imports: [TabellaDatiComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GraficoBarreComponent {
  readonly etichette = input.required<string[]>();
  readonly serie = input.required<SerieGrafico[]>();
  readonly confronto = input<{ nome: string; valori: number[] } | null>(null);
  readonly formato = input<FormatoValori>({ decimali: 2 });
  /** Riepilogo testuale per gli screen reader (aria-label del grafico e didascalia della tabella). */
  readonly descrizione = input.required<string>();
  /** Intestazione della colonna delle etichette nella tabella accessibile. */
  readonly intestazione = input('Mese');
  readonly altezza = input(220);

  private readonly canvas = viewChild.required<ElementRef<HTMLCanvasElement>>('canvas');

  readonly serieTabella = computed<SerieGrafico[]>(() => {
    const confronto = this.confronto();
    return confronto ? [...this.serie(), { nome: confronto.nome, valori: confronto.valori }] : this.serie();
  });

  constructor() {
    collegaGrafico(this.canvas, (tema) =>
      configBarre(
        {
          etichette: this.etichette(),
          serie: this.serie(),
          confronto: this.confronto() ?? undefined,
          formato: this.formato(),
        },
        tema,
      ),
    );
  }
}
