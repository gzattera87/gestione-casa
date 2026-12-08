import { ChangeDetectionStrategy, Component, input } from '@angular/core';

import { formattaValore } from './formati';
import type { FormatoValori, SerieGrafico } from './tipi';

/** Gli stessi valori del grafico in una tabella, nascosta alla vista ma letta dagli screen reader. */
@Component({
  selector: 'app-tabella-dati',
  template: `
    <table>
      <caption>
        {{
          didascalia()
        }}
      </caption>
      <thead>
        <tr>
          <th scope="col">{{ intestazione() }}</th>
          @for (s of serie(); track $index) {
            <th scope="col">{{ s.nome }}</th>
          }
        </tr>
      </thead>
      <tbody>
        @for (etichetta of etichette(); track $index; let i = $index) {
          <tr>
            <th scope="row">{{ etichetta }}</th>
            @for (s of serie(); track $index) {
              <td>{{ testo(s.valori[i]) }}</td>
            }
          </tr>
        }
      </tbody>
    </table>
  `,
  styles: `
    :host {
      position: absolute;
      width: 1px;
      height: 1px;
      overflow: hidden;
      clip-path: inset(50%);
      white-space: nowrap;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TabellaDatiComponent {
  readonly didascalia = input.required<string>();
  readonly intestazione = input('');
  readonly etichette = input.required<string[]>();
  readonly serie = input.required<SerieGrafico[]>();
  readonly formato = input<FormatoValori>({ decimali: 2 });

  testo(valore: number | null | undefined): string {
    return valore === null || valore === undefined ? '—' : formattaValore(valore, this.formato());
  }
}
