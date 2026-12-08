import { ChangeDetectionStrategy, Component, type ElementRef, input, viewChild } from '@angular/core';

import { collegaGrafico } from './collega-grafico';
import { configLinee } from './config-linee';
import { TabellaDatiComponent } from './tabella-dati.component';
import type { FormatoValori, SerieGrafico } from './tipi';

/** Una linea con punti per serie, su un asse a categorie. */
@Component({
  selector: 'app-grafico-linee',
  template: `
    <div class="area" [style.height.px]="altezza()">
      <canvas #canvas role="img" [attr.aria-label]="descrizione()"></canvas>
    </div>
    <app-tabella-dati
      [didascalia]="descrizione()"
      [intestazione]="intestazione()"
      [etichette]="etichette()"
      [serie]="serie()"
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
export class GraficoLineeComponent {
  readonly etichette = input.required<string[]>();
  readonly serie = input.required<SerieGrafico[]>();
  readonly formato = input<FormatoValori>({ decimali: 2 });
  readonly descrizione = input.required<string>();
  readonly intestazione = input('Periodo');
  readonly altezza = input(200);

  private readonly canvas = viewChild.required<ElementRef<HTMLCanvasElement>>('canvas');

  constructor() {
    collegaGrafico(this.canvas, (tema) =>
      configLinee({ etichette: this.etichette(), serie: this.serie(), formato: this.formato() }, tema),
    );
  }
}
