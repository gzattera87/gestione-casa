import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';

import { CREA_GRAFICO, type IstanzaGrafico } from './chart-setup';
import type { ConfigurazioneGrafico } from './config-barre';
import { GraficoBarreComponent } from './grafico-barre.component';
import { GraficoLineeComponent } from './grafico-linee.component';
import type { SerieGrafico } from './tipi';

@Component({
  imports: [GraficoBarreComponent, GraficoLineeComponent],
  template: `
    @if (visibile()) {
      <app-grafico-barre
        [etichette]="['gen', 'feb']"
        [serie]="serie()"
        [confronto]="{ nome: '2026', valori: [5, 6] }"
        descrizione="Spesa mensile 2027"
      ></app-grafico-barre>
      <app-grafico-linee
        [etichette]="['nov–dic 26']"
        [serie]="[{ nome: 'Luce casa', valori: [0.2824] }]"
        [formato]="{ decimali: 4, suffisso: '/kWh' }"
        descrizione="Costo unitario"
      ></app-grafico-linee>
    }
  `,
})
class OspiteComponent {
  readonly visibile = signal(true);
  readonly serie = signal<SerieGrafico[]>([{ nome: 'Casa', valori: [10, 20] }]);
}

describe('Componenti grafico', () => {
  let creati: { canvas: HTMLCanvasElement; configurazione: ConfigurazioneGrafico; istanza: IstanzaGrafico }[];

  beforeEach(async () => {
    creati = [];
    await TestBed.configureTestingModule({
      imports: [OspiteComponent],
      providers: [
        {
          provide: CREA_GRAFICO,
          useValue: (canvas: HTMLCanvasElement, configurazione: ConfigurazioneGrafico) => {
            const istanza: IstanzaGrafico = {
              data: configurazione.data,
              options: configurazione.options,
              update: vi.fn(),
              destroy: vi.fn(),
            };
            creati.push({ canvas, configurazione, istanza });
            return istanza;
          },
        },
      ],
    }).compileComponents();
  });

  async function crea() {
    const fixture = TestBed.createComponent(OspiteComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    return fixture;
  }

  it('crea un grafico per componente sul suo canvas, una volta', async () => {
    await crea();

    expect(creati).toHaveLength(2);
    expect(creati[0]!.canvas.tagName).toBe('CANVAS');
    expect(creati[0]!.configurazione.type).toBe('bar');
    expect(creati[1]!.configurazione.type).toBe('line');
  });

  it('aggiorna il grafico quando cambiano gli input, senza ricrearlo', async () => {
    const fixture = await crea();

    fixture.componentInstance.serie.set([{ nome: 'Casa', valori: [11, 22] }]);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(creati).toHaveLength(2);
    const barre = creati[0]!.istanza;
    expect(barre.update).toHaveBeenCalled();
    expect(barre.data.datasets[0]!.data).toEqual([11, 22]);
  });

  it('distrugge i grafici con i componenti', async () => {
    const fixture = await crea();

    fixture.componentInstance.visibile.set(false);
    fixture.detectChanges();

    expect(creati[0]!.istanza.destroy).toHaveBeenCalled();
    expect(creati[1]!.istanza.destroy).toHaveBeenCalled();
  });

  it('descrive il grafico e ne ripete i valori in una tabella per gli screen reader', async () => {
    const el = (await crea()).nativeElement as HTMLElement;

    const canvas = el.querySelector('app-grafico-barre canvas')!;
    expect(canvas.getAttribute('role')).toBe('img');
    expect(canvas.getAttribute('aria-label')).toBe('Spesa mensile 2027');

    const righe = el.querySelectorAll('app-grafico-barre tbody tr');
    expect(righe).toHaveLength(2);
    expect(righe[1]!.textContent).toContain('feb');
    expect(righe[1]!.textContent).toContain('20,00 €');
    expect(righe[1]!.textContent).toContain('6,00 €');
    expect(el.querySelector('app-grafico-linee tbody')!.textContent).toContain('0,2824 €/kWh');
  });
});
