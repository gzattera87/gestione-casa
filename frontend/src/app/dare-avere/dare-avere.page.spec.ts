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
} as VoceDareAvere;
const SALDATA = {
  ...APERTA,
  id: 2,
  tipo: 'Credito',
  controparte: 'Gino',
  saldata: true,
  dataSaldo: '2027-02-10',
  modalitaSaldoNome: 'Contanti',
} as VoceDareAvere;

const ELENCO: ElencoDareAvere = { voci: [APERTA, SALDATA], totali: { debiti: 50, crediti: 55, saldo: 5 } };

describe('DareAverePage', () => {
  const servizio = { elenco: vi.fn(), annullaSaldo: vi.fn(), elimina: vi.fn() };
  const toast = { create: vi.fn().mockResolvedValue({ present: vi.fn() }) };
  const alert = {
    create: vi.fn().mockResolvedValue({
      present: vi.fn(),
      onDidDismiss: () => Promise.resolve({ role: 'destructive' }),
    }),
  };
  const modali = { create: vi.fn() };
  const sliding = { close: vi.fn() } as unknown as IonItemSliding;

  beforeEach(() => {
    vi.clearAllMocks();
    servizio.elenco.mockResolvedValue(ELENCO);
    TestBed.configureTestingModule({
      imports: [DareAverePage],
      providers: [
        provideRouter([]),
        { provide: DareAvereService, useValue: servizio },
        { provide: CategorieService, useValue: {} },
        { provide: ModalitaPagamentoService, useValue: {} },
        {
          provide: AbitazioneCorrenteService,
          useValue: { abitazioneId: signal(7), abitazioni: signal([]), abitazione: signal(null) },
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
});
