import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AlertController, type IonItemSliding, ModalController, ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import { CategorieService } from '../anagrafiche/categorie.service';
import { ModalitaPagamentoService } from '../anagrafiche/modalita-pagamento.service';
import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { ElencoDareAvere, VoceDareAvere } from '../core/modelli';

import { DareAverePage } from './dare-avere.page';
import { DareAvereService } from './dare-avere.service';

const APERTA = {
  id: 1,
  tipo: 'Debito',
  controparte: 'Paolo',
  importo: 50,
  data: '2027-02-02',
  descrizione: null,
  saldata: false,
  vociNelSaldo: 0,
  importoSaldo: null,
} as VoceDareAvere;
const SALDATA = {
  ...APERTA,
  id: 2,
  tipo: 'Credito',
  controparte: 'Gino',
  saldata: true,
  dataSaldo: '2027-02-10',
  modalitaSaldoNome: 'Contanti',
  vociNelSaldo: 1,
  importoSaldo: 50,
} as VoceDareAvere;

const ELENCO: ElencoDareAvere = { voci: [APERTA, SALDATA], totali: { debiti: 50, crediti: 55, saldo: 5 } };

describe('DareAverePage', () => {
  const servizio = { elenco: vi.fn(), annullaSaldo: vi.fn(), elimina: vi.fn(), impostazioni: vi.fn() };
  const toast = { create: vi.fn().mockResolvedValue({ present: vi.fn() }) };
  const alert = {
    create: vi.fn().mockResolvedValue({
      present: vi.fn(),
      onDidDismiss: () => Promise.resolve({ role: 'destructive' }),
    }),
  };
  const modali = { create: vi.fn() };
  const abitazioneId = signal(7);
  const categorie = { elenco: vi.fn().mockResolvedValue([]) };
  const modalita = { elenco: vi.fn().mockResolvedValue([]) };
  const sliding = { close: vi.fn() } as unknown as IonItemSliding;

  beforeEach(() => {
    vi.clearAllMocks();
    servizio.elenco.mockResolvedValue(ELENCO);
    servizio.impostazioni.mockResolvedValue({});
    abitazioneId.set(7);
    TestBed.configureTestingModule({
      imports: [DareAverePage],
      providers: [
        provideRouter([]),
        { provide: DareAvereService, useValue: servizio },
        { provide: CategorieService, useValue: categorie },
        { provide: ModalitaPagamentoService, useValue: modalita },
        {
          provide: AbitazioneCorrenteService,
          useValue: { abitazioneId, abitazioni: signal([]), abitazione: signal(null) },
        },
        { provide: ModalController, useValue: modali },
        { provide: AlertController, useValue: alert },
        { provide: ToastController, useValue: toast },
      ],
    });
    // L'intestazione ha componenti con servizi propri, non interessanti qui.
    TestBed.overrideComponent(DareAverePage, { set: { schemas: [] } });
  });

  async function stabilizza(fixture: ComponentFixture<DareAverePage>): Promise<HTMLElement> {
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise((fine) => setTimeout(fine));
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('mostra i totali delle voci aperte', async () => {
    const el = await stabilizza(TestBed.createComponent(DareAverePage));

    expect(servizio.elenco).toHaveBeenCalledWith('aperte');
    expect(el.querySelector('.debiti strong')?.textContent).toContain('50');
    expect(el.querySelector('.crediti strong')?.textContent).toContain('55');
    expect(el.querySelector('.saldo strong')?.textContent).toContain('5');
  });

  it("ricarica l'elenco quando cambia il filtro", async () => {
    const fixture = TestBed.createComponent(DareAverePage);
    await stabilizza(fixture);

    fixture.componentInstance.filtra('saldate');
    await stabilizza(fixture);

    expect(servizio.elenco).toHaveBeenLastCalledWith('saldate');
  });

  it('offre azioni diverse per voci aperte e saldate', async () => {
    const el = await stabilizza(TestBed.createComponent(DareAverePage));
    const [aperta, saldata] = [...el.querySelectorAll('ion-item-sliding')];

    expect(aperta.querySelector('.salda')).not.toBeNull();
    expect(aperta.querySelector('.modifica')).not.toBeNull();
    expect(aperta.querySelector('.annulla-saldo')).toBeNull();
    expect(saldata.querySelector('.annulla-saldo')).not.toBeNull();
    expect(saldata.querySelector('.salda')).toBeNull();
    expect(saldata.querySelector('.modifica')).toBeNull();
    expect(saldata.querySelector('.elimina')).not.toBeNull();
  });

  it('toccando una voce saldata spiega di annullare prima il saldo', async () => {
    const fixture = TestBed.createComponent(DareAverePage);
    await stabilizza(fixture);

    await fixture.componentInstance.apri(SALDATA);

    expect(modali.create).not.toHaveBeenCalled();
    expect(toast.create.mock.calls[0][0].message).toContain('annulla prima il saldo');
  });

  it('mostra il messaggio del server per un 409 e ricarica', async () => {
    const detail = 'La voce non è saldata.';
    servizio.annullaSaldo.mockRejectedValue(new HttpErrorResponse({ status: 409, error: { detail } }));
    const fixture = TestBed.createComponent(DareAverePage);
    await stabilizza(fixture);

    await fixture.componentInstance.annullaSaldo(SALDATA, sliding);

    expect(servizio.annullaSaldo).toHaveBeenCalledWith(2);
    expect(toast.create.mock.calls[0][0].message).toBe(detail);
    expect(servizio.elenco).toHaveBeenCalledTimes(2);
  });

  describe('selezione multipla', () => {
    const SECONDA = { ...APERTA, id: 3, controparte: 'paolo', importo: 20.1 } as VoceDareAvere;
    const ALTRA_CONTROPARTE = { ...APERTA, id: 4, controparte: 'Sara' } as VoceDareAvere;
    const CREDITO = { ...APERTA, id: 5, tipo: 'Credito' } as VoceDareAvere;
    const APERTE: ElencoDareAvere = { ...ELENCO, voci: [APERTA, SECONDA, ALTRA_CONTROPARTE, CREDITO] };

    async function inSelezione(): Promise<{ fixture: ComponentFixture<DareAverePage>; el: HTMLElement }> {
      servizio.elenco.mockResolvedValue(APERTE);
      const fixture = TestBed.createComponent(DareAverePage);
      const el = await stabilizza(fixture);
      el.querySelector<HTMLElement>('.seleziona')!.click();
      fixture.detectChanges();
      return { fixture, el };
    }

    const righe = (el: HTMLElement) => [...el.querySelectorAll<HTMLElement>('ion-item.voce')];

    function tocca(fixture: ComponentFixture<DareAverePage>, el: HTMLElement, indice: number): void {
      righe(el)[indice].click();
      fixture.detectChanges();
    }

    function modaleChiusaCon(role: string, data?: unknown): void {
      modali.create.mockResolvedValue({ present: vi.fn(), onWillDismiss: () => Promise.resolve({ role, data }) });
    }

    it('il pulsante manca con meno di due voci aperte o con altri filtri', async () => {
      const fixture = TestBed.createComponent(DareAverePage);
      const el = await stabilizza(fixture);
      expect(el.querySelector('.seleziona')).toBeNull();

      servizio.elenco.mockResolvedValue(APERTE);
      fixture.componentInstance.filtra('tutte');
      await stabilizza(fixture);
      expect(el.querySelector('.seleziona')).toBeNull();
    });

    it('il tocco seleziona invece di aprire la modifica e mostra numero e totale', async () => {
      const { fixture, el } = await inSelezione();
      expect(el.querySelector('ion-fab')).toBeNull();
      expect(el.querySelectorAll('ion-checkbox')).toHaveLength(4);

      tocca(fixture, el, 0);
      tocca(fixture, el, 1);

      expect(modali.create).not.toHaveBeenCalled();
      const riepilogo = el.querySelector('.riepilogo-selezione')!.textContent!;
      expect(riepilogo).toContain('2 voci');
      expect(riepilogo).toContain('70.10');
      expect(riepilogo).toContain('stessa controparte');
    });

    it('blocca le voci di tipo o controparte diversi', async () => {
      const { fixture, el } = await inSelezione();
      const c = fixture.componentInstance;

      tocca(fixture, el, 0);
      tocca(fixture, el, 2);
      tocca(fixture, el, 3);

      expect([SECONDA, ALTRA_CONTROPARTE, CREDITO].map((v) => c.selezionabile(v))).toEqual([true, false, false]);
      expect(c.selezionate().map((v) => v.id)).toEqual([1]);
      tocca(fixture, el, 0);
      expect(c.selezionabile(CREDITO)).toBe(true);
    });

    it('si svuota annullando, cambiando filtro o abitazione', async () => {
      const { fixture, el } = await inSelezione();
      const c = fixture.componentInstance;

      for (const esci of [
        () => el.querySelector<HTMLElement>('.annulla-selezione')!.click(),
        () => c.filtra('saldate'),
        () => abitazioneId.set(8),
      ]) {
        c.filtra('aperte');
        await stabilizza(fixture);
        c.seleziona();
        c.alterna(APERTA);
        fixture.detectChanges();
        esci();
        await stabilizza(fixture);
        expect(c.inSelezione()).toBe(false);
        expect(c.selezionate()).toEqual([]);
      }
    });

    it('dopo una ricarica toglie le voci non più presenti', async () => {
      const { fixture, el } = await inSelezione();
      tocca(fixture, el, 0);
      tocca(fixture, el, 1);
      servizio.elenco.mockResolvedValue({ ...ELENCO, voci: [SECONDA] });

      fixture.componentInstance.ionViewWillEnter();
      fixture.componentInstance.ionViewWillEnter();
      await stabilizza(fixture);

      expect(fixture.componentInstance.selezionate().map((v) => v.id)).toEqual([3]);
    });

    it('dopo il saldo chiude la selezione, ricarica e mostra gli avvisi di soglia', async () => {
      const { fixture, el } = await inSelezione();
      tocca(fixture, el, 0);
      tocca(fixture, el, 1);
      const avviso = { categoriaNome: 'Prestiti', periodo: 'Mensile', importoSoglia: 10, speso: 70.1, superata: true };
      modaleChiusaCon('saldata', { voci: [], avvisiSoglia: [avviso] });

      await fixture.componentInstance.saldaSelezionate();

      expect(modali.create.mock.calls[0][0].componentProps.voci).toEqual([APERTA, SECONDA]);
      expect(fixture.componentInstance.inSelezione()).toBe(false);
      expect(servizio.elenco).toHaveBeenCalledTimes(2);
      expect(toast.create).toHaveBeenCalled();
    });

    it('con la rinuncia nel modulo la selezione resta', async () => {
      const { fixture, el } = await inSelezione();
      tocca(fixture, el, 0);
      modaleChiusaCon('cancel');

      await fixture.componentInstance.saldaSelezionate();

      expect(fixture.componentInstance.inSelezione()).toBe(true);
      expect(fixture.componentInstance.selezionate()).toEqual([APERTA]);
    });
  });

  describe('voci saldate insieme', () => {
    const RAGGRUPPATA = { ...SALDATA, vociNelSaldo: 3, importoSaldo: 82.5 } as VoceDareAvere;

    function sceglie(role: string): void {
      alert.create.mockResolvedValueOnce({ present: vi.fn(), onDidDismiss: () => Promise.resolve({ role }) });
    }

    it('indica quante voci ha il pagamento solo per i gruppi', async () => {
      servizio.elenco.mockResolvedValue({ ...ELENCO, voci: [RAGGRUPPATA, { ...SALDATA, id: 9 }] });

      const el = await stabilizza(TestBed.createComponent(DareAverePage));
      const [gruppo, singola] = [...el.querySelectorAll('ion-item-sliding')];

      expect(gruppo.querySelector('.gruppo')?.textContent).toContain('altre 2 voci');
      expect(gruppo.querySelector('.gruppo')?.textContent).toContain('82.50');
      expect(singola.querySelector('.gruppo')).toBeNull();
    });

    it.each(['voce', 'gruppo'])('annullando con la scelta "%s" invia quell\'ambito', async (ambito) => {
      const fixture = TestBed.createComponent(DareAverePage);
      await stabilizza(fixture);
      sceglie(ambito);

      await fixture.componentInstance.annullaSaldo(RAGGRUPPATA, sliding);

      expect(alert.create.mock.calls[0][0].buttons.map((b: { text: string }) => b.text)).toEqual([
        'No',
        'Solo questa voce',
        'Tutto il gruppo',
      ]);
      expect(servizio.annullaSaldo).toHaveBeenCalledWith(2, ambito);
    });

    it('con "No" non chiama il servizio', async () => {
      const fixture = TestBed.createComponent(DareAverePage);
      await stabilizza(fixture);
      sceglie('cancel');

      await fixture.componentInstance.annullaSaldo(RAGGRUPPATA, sliding);

      expect(servizio.annullaSaldo).not.toHaveBeenCalled();
    });

    it('eliminando spiega che il movimento viene ridotto', async () => {
      const fixture = TestBed.createComponent(DareAverePage);
      await stabilizza(fixture);

      await fixture.componentInstance.elimina(RAGGRUPPATA, sliding);

      expect(alert.create.mock.calls[0][0].message).toContain('ridotto');
      expect(servizio.elimina).toHaveBeenCalledWith(2);
    });
  });
});
