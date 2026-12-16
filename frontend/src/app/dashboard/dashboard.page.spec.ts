import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ModalController, ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { CostiUnitari, EntrateAnno, SpeseAnno, UtenzeAnno } from '../core/modelli';
import { RipartizioneService } from '../ripartizione/ripartizione.service';
import { CREA_GRAFICO } from '../shared/grafici/chart-setup';
import { campiConRicerca } from '../shared/lookup-ricerca/testing';

import { DashboardPage } from './dashboard.page';
import { DashboardService } from './dashboard.service';

const ANNO = new Date().getFullYear();

function spese(anno: number, totale: number, precedente: number): SpeseAnno {
  return {
    anno,
    mesi: Array.from({ length: 12 }, (_, i) => ({
      mese: i + 1,
      totale: i === 0 ? totale : 0,
      totaleAnnoPrecedente: i === 0 ? precedente : 0,
      categorie: i === 0 && totale > 0 ? [{ categoriaId: 1, importo: totale }] : [],
    })),
    totale,
    totaleAnnoPrecedente: precedente,
    categorie: totale > 0 ? [{ id: 1, nome: 'Casa', colore: '#6D4C41', icona: 'home', attiva: true, totale }] : [],
    membri:
      totale > 0
        ? [
            { utenteId: 1, nome: 'Mario', membroAttuale: true, totale: totale - 80 },
            { utenteId: 2, nome: 'Luca', membroAttuale: false, totale: 80 },
          ]
        : [],
  };
}

function entrate(anno: number, totale: number, precedente: number): EntrateAnno {
  const { membri: _, ...resto } = spese(anno, totale, precedente);
  return {
    ...resto,
    categorie: totale > 0 ? [{ id: 1, nome: 'Stipendio', colore: null, icona: null, attiva: true, totale }] : [],
  };
}

function utenze(anno: number, totale: number): UtenzeAnno {
  return {
    anno,
    mesi: Array.from({ length: 12 }, (_, i) => ({
      mese: i + 1,
      totale: i === 0 ? totale : 0,
      totaleAnnoPrecedente: 0,
      utenze: i === 0 && totale > 0 ? [{ utenzaId: 4, importo: totale }] : [],
    })),
    totale,
    totaleAnnoPrecedente: 0,
    utenze: totale > 0 ? [{ id: 4, nome: 'Luce casa', tipo: 'Luce', attiva: true, totale }] : [],
  };
}

const COSTI: CostiUnitari = {
  dal: '2025-01',
  al: '2026-12',
  serie: [
    {
      utenzaId: 4,
      nome: 'Luce casa',
      tipo: 'Luce',
      unitaMisura: 'kWh',
      punti: [
        {
          bollettaId: 9,
          periodoDal: '2026-11-01',
          periodoAl: '2026-12-31',
          consumo: 420,
          importo: 118.6,
          costoUnitario: 0.2824,
        },
      ],
    },
  ],
};

describe('DashboardPage', () => {
  const abitazioneId = signal<number | null>(7);
  const servizio = {
    spese: vi.fn(),
    entrate: vi.fn(),
    utenze: vi.fn(),
    costiUnitari: vi.fn(),
  };
  const toast = { create: vi.fn().mockResolvedValue({ present: vi.fn() }) };
  const ripartizione = { impostazioni: vi.fn(), saldi: vi.fn() };

  beforeEach(async () => {
    abitazioneId.set(7);
    servizio.spese.mockReset().mockImplementation((anno: number) => Promise.resolve(spese(anno, 12600, 12000)));
    servizio.entrate.mockReset().mockImplementation((anno: number) => Promise.resolve(entrate(anno, 27000, 25000)));
    servizio.utenze.mockReset().mockImplementation((anno: number) => Promise.resolve(utenze(anno, 118.6)));
    servizio.costiUnitari.mockReset().mockResolvedValue(COSTI);
    toast.create.mockClear();
    ripartizione.impostazioni.mockReset().mockResolvedValue({ attiva: false, dal: null, quote: [] });
    ripartizione.saldi.mockReset();

    await TestBed.configureTestingModule({
      imports: [DashboardPage],
      providers: [
        provideRouter([]),
        { provide: DashboardService, useValue: servizio },
        { provide: RipartizioneService, useValue: ripartizione },
        {
          provide: AbitazioneCorrenteService,
          useValue: {
            me: signal({ id: 2, email: 'anna@x', nomeVisualizzato: 'Anna', abitazioni: [] }),
            abitazioni: signal([]),
            abitazione: signal(null),
            abitazioneId,
          },
        },
        { provide: ModalController, useValue: {} },
        { provide: ToastController, useValue: toast },
        {
          provide: CREA_GRAFICO,
          useValue: () => ({ data: {}, options: {}, update: vi.fn(), destroy: vi.fn() }),
        },
      ],
    }).compileComponents();
  });

  /** Lascia risolvere le chiamate simulate al servizio e aggiorna la vista. */
  async function stabilizza(fixture: ComponentFixture<DashboardPage>): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise((fine) => setTimeout(fine));
    fixture.detectChanges();
  }

  async function crea() {
    const fixture = TestBed.createComponent(DashboardPage);
    await stabilizza(fixture);
    return { fixture, el: fixture.nativeElement as HTMLElement };
  }

  it('all apertura mostra l anno corrente dell abitazione corrente', async () => {
    const { el } = await crea();

    expect(servizio.spese).toHaveBeenCalledWith(ANNO);
    expect(servizio.entrate).toHaveBeenCalledWith(ANNO);
    expect(servizio.utenze).toHaveBeenCalledWith(ANNO);
    expect(servizio.costiUnitari).toHaveBeenCalledWith();
    expect(el.querySelector('ion-title.anno')!.textContent).toContain(String(ANNO));
    // Non si va oltre l'anno corrente.
    expect(el.querySelector<HTMLIonButtonElement>('ion-button.anno-successivo')!.disabled).toBe(true);
  });

  it('mostra le cinque sezioni con la variazione sull anno precedente', async () => {
    const { el } = await crea();

    expect(el.querySelector('.riepilogo')).not.toBeNull();
    expect(el.querySelector('.sezione-spese app-grafico-barre')).not.toBeNull();
    expect(el.querySelector('.sezione-utenze app-grafico-barre')).not.toBeNull();
    expect(el.querySelector('.sezione-costi app-grafico-linee')).not.toBeNull();
    expect(el.querySelector('.sezione-costi h3')!.textContent).toContain('€/kWh · Luce casa');
    expect(el.querySelector('.variazione-spese')!.textContent).toContain(`+5,0% rispetto al ${ANNO - 1}`);

    const membri = el.querySelectorAll('.sezione-membri ion-item.membro');
    expect(membri).toHaveLength(2);
    expect(membri[1]!.classList).toContain('ex');
    expect(membri[1]!.textContent).toContain('ex membro');
  });

  describe('utenze per categoria', () => {
    const conCategorie = (anno: number): UtenzeAnno => {
      const base = utenze(anno, 118.6);
      const mesi = (totale: number) =>
        base.mesi.map((m) => ({
          mese: m.mese,
          totale: m.mese === 1 ? totale : 0,
          totaleAnnoPrecedente: m.mese === 1 ? 100 : 0,
        }));
      return {
        ...base,
        utenze: [{ ...base.utenze[0]!, categoriaUtenzaId: 5 }],
        categorie: [
          {
            id: 5,
            nome: 'Spesa energetica',
            totale: 118.6,
            totaleAnnoPrecedente: 100,
            conguagli: 20,
            conguagliAnnoPrecedente: 0,
            mesi: mesi(118.6),
          },
        ],
      };
    };
    const testo = (el: Element | null): string => el?.textContent?.replace(/\s+/g, ' ').trim() ?? '';

    it('ricerca attiva sul filtro dei grafici', async () => {
      servizio.utenze.mockImplementation((anno: number) => Promise.resolve(conCategorie(anno)));

      const { fixture } = await crea();

      expect(campiConRicerca(fixture)).toEqual(['filtro-categoria']);
    });

    it('mostra totale, variazione e conguagli di ogni categoria', async () => {
      servizio.utenze.mockImplementation((anno: number) => Promise.resolve(conCategorie(anno)));

      const { el } = await crea();

      const riga = testo(el.querySelector('.sezione-categorie ion-item.categoria'));
      expect(riga).toContain('Spesa energetica');
      expect(riga).toContain(`+18,6% rispetto al ${ANNO - 1}`);
      expect(riga).toMatch(/di cui conguagli .*20\.00/);
      expect(riga).toContain('118.60');
      expect(el.querySelector('.invito-categorie')).toBeNull();
    });

    it('il filtro parte da "Tutte", si applica ai grafici e torna a "Tutte" cambiando abitazione', async () => {
      servizio.utenze.mockImplementation((anno: number) => Promise.resolve(conCategorie(anno)));
      servizio.costiUnitari.mockResolvedValue({
        ...COSTI,
        serie: [
          { ...COSTI.serie[0]!, categoriaUtenzaId: 5 },
          { ...COSTI.serie[0]!, utenzaId: 8, nome: 'Box', categoriaUtenzaId: null },
        ],
      });
      const { fixture } = await crea();
      const pagina = fixture.componentInstance;
      const nomiCosti = () => pagina.graficiCosti().flatMap((g) => g.serie.map((s) => s.nome));
      expect(pagina.filtro()).toBe('tutte');
      expect(nomiCosti()).toEqual(['Luce casa', 'Box']);

      pagina.categoriaScelta.set(5);
      expect(nomiCosti()).toEqual(['Luce casa']);
      expect(pagina.confrontoUtenze()!.valori[0]).toBe(100);

      abitazioneId.set(8);
      await stabilizza(fixture);

      expect(pagina.filtro()).toBe('tutte');
      expect(nomiCosti()).toEqual(['Luce casa', 'Box']);
    });

    it('senza utenze con categoria invita ad assegnarne una', async () => {
      const { el } = await crea();

      expect(testo(el.querySelector('.invito-categorie'))).toContain('Impostazioni → Utenze');
      expect(el.querySelector('.filtro-categoria')).toBeNull();
    });
  });

  it('cambiando anno ricarica e confronta con l anno prima', async () => {
    const { fixture, el } = await crea();

    el.querySelector<HTMLElement>('ion-button.anno-precedente')!.click();
    await stabilizza(fixture);

    expect(servizio.spese).toHaveBeenLastCalledWith(ANNO - 1);
    expect(servizio.entrate).toHaveBeenLastCalledWith(ANNO - 1);
    expect(servizio.utenze).toHaveBeenLastCalledWith(ANNO - 1);
    expect(el.querySelector('ion-title.anno')!.textContent).toContain(String(ANNO - 1));
    expect(el.querySelector('.variazione-spese')!.textContent).toContain(`rispetto al ${ANNO - 2}`);
  });

  it('cambiando abitazione ricarica i dati', async () => {
    const { fixture } = await crea();
    expect(servizio.spese).toHaveBeenCalledTimes(1);

    abitazioneId.set(8);
    await stabilizza(fixture);

    expect(servizio.spese).toHaveBeenCalledTimes(2);
    expect(servizio.costiUnitari).toHaveBeenCalledTimes(2);
  });

  it('mostra le entrate dell anno con la variazione e il grafico mensile', async () => {
    const { el } = await crea();

    expect(el.querySelector('.riepilogo')!.textContent).toContain(`Entrate ${ANNO}`);
    expect(el.querySelector('.totale-entrate')!.textContent).toContain('27,000.00');
    expect(el.querySelector('.variazione-entrate')!.textContent).toContain(`+8,0% rispetto al ${ANNO - 1}`);
    expect(el.querySelector('.sezione-entrate app-grafico-barre')).not.toBeNull();
  });

  it('con sole entrate mostra la dashboard, non il messaggio di nessun dato', async () => {
    servizio.spese.mockImplementation((anno: number) => Promise.resolve(spese(anno, 0, 0)));
    servizio.utenze.mockImplementation((anno: number) => Promise.resolve(utenze(anno, 0)));

    const { el } = await crea();

    expect(el.querySelector('.vuota')).toBeNull();
    expect(el.querySelector('.sezione-entrate app-grafico-barre')).not.toBeNull();
  });

  it('senza entrate visibili mostra il riquadro a zero e la nota', async () => {
    servizio.entrate.mockImplementation((anno: number) => Promise.resolve(entrate(anno, 0, 0)));

    const { el } = await crea();

    expect(el.querySelector('.totale-entrate')!.textContent).toContain('0.00');
    expect(el.querySelector('.sezione-entrate app-grafico-barre')).toBeNull();
    expect(el.querySelector('.sezione-entrate')!.textContent).toContain(`Nessuna entrata nel ${ANNO}`);
  });

  it('senza uscite né bollette né entrate invita a registrarle al posto dei grafici', async () => {
    servizio.entrate.mockImplementation((anno: number) => Promise.resolve(entrate(anno, 0, 0)));
    servizio.spese.mockImplementation((anno: number) => Promise.resolve(spese(anno, 0, 0)));
    servizio.utenze.mockImplementation((anno: number) => Promise.resolve(utenze(anno, 0)));
    servizio.costiUnitari.mockResolvedValue({ dal: '2025-01', al: '2026-12', serie: [] });

    const { el } = await crea();

    expect(el.querySelector('.vuota')!.textContent).toContain('Registra movimenti e bollette');
    expect(el.querySelector('app-grafico-barre')).toBeNull();
    expect(el.querySelector('.riepilogo')).toBeNull();
  });

  it('senza anno precedente non mostra la variazione', async () => {
    servizio.spese.mockImplementation((anno: number) => Promise.resolve(spese(anno, 500, 0)));

    const { el } = await crea();

    expect(el.querySelector('.variazione-spese')).toBeNull();
    expect(el.querySelector('.riepilogo')!.textContent).toContain(`Nessun dato per il ${ANNO - 1}`);
  });

  it('in caso di errore mostra un toast con "Riprova"', async () => {
    servizio.spese.mockRejectedValue(new Error('rete'));

    await crea();

    expect(toast.create).toHaveBeenCalledWith(
      expect.objectContaining({ color: 'danger', buttons: [expect.objectContaining({ text: 'Riprova' })] }),
    );
  });

  it('con la ripartizione attiva mostra la card "Conti tra membri" con il mio saldo', async () => {
    ripartizione.impostazioni.mockResolvedValue({ attiva: true, dal: '2027-01-01', quote: [] });
    ripartizione.saldi.mockResolvedValue({
      al: null,
      membri: [
        {
          utenteId: 1,
          nome: 'Mario',
          exMembro: false,
          pagato: 600,
          dovuto: 480,
          regolatoDato: 0,
          regolatoRicevuto: 0,
          saldo: 120,
        },
        {
          utenteId: 2,
          nome: 'Anna',
          exMembro: false,
          pagato: 360,
          dovuto: 480,
          regolatoDato: 0,
          regolatoRicevuto: 0,
          saldo: -120,
        },
      ],
      trasferimenti: [{ daUtenteId: 2, daNome: 'Anna', aUtenteId: 1, aNome: 'Mario', importo: 120 }],
    });

    const { el } = await crea();

    const card = el.querySelector('ion-card.conti');
    expect(card).not.toBeNull();
    expect(card!.textContent).toContain('Devi dare');
    expect(card!.textContent).toContain('1 trasferimento');
  });

  it('con la ripartizione disattivata la card non compare', async () => {
    const { el } = await crea();

    expect(el.querySelector('ion-card.conti')).toBeNull();
    expect(ripartizione.saldi).not.toHaveBeenCalled();
  });
});
