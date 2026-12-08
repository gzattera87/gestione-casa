import { TestBed } from '@angular/core/testing';
import { ModalController } from '@ionic/angular';
import { vi } from 'vitest';

import { oggiIso } from '../movimenti/importi';

import { RegolamentoModaleComponent } from './regolamento-modale.component';
import { RipartizioneService } from './ripartizione.service';

const PERSONE = [
  { utenteId: 1, nome: 'Mario' },
  { utenteId: 2, nome: 'Anna' },
];

describe('RegolamentoModaleComponent', () => {
  const servizio = { creaRegolamento: vi.fn(), modificaRegolamento: vi.fn() };
  const modale = { dismiss: vi.fn().mockResolvedValue(true) };

  beforeEach(() => {
    vi.clearAllMocks();
    TestBed.configureTestingModule({
      imports: [RegolamentoModaleComponent],
      providers: [
        { provide: RipartizioneService, useValue: servizio },
        { provide: ModalController, useValue: modale },
      ],
    });
  });

  function crea(props: Record<string, unknown> = {}) {
    const fixture = TestBed.createComponent(RegolamentoModaleComponent);
    fixture.componentRef.setInput('persone', PERSONE);
    for (const [nome, valore] of Object.entries(props)) {
      fixture.componentRef.setInput(nome, valore);
    }
    fixture.detectChanges();
    return fixture.componentInstance;
  }

  it('da un trasferimento suggerito si apre compilato con la data di oggi', async () => {
    servizio.creaRegolamento.mockResolvedValue({ id: 4 });
    const c = crea({ proposta: { daUtenteId: 2, aUtenteId: 1, importo: 120 } });

    expect(c.form.getRawValue()).toEqual({ daUtenteId: 2, aUtenteId: 1, importo: '120,00', data: oggiIso(), nota: '' });

    await c.salva();
    expect(servizio.creaRegolamento).toHaveBeenCalledWith({
      daUtenteId: 2,
      aUtenteId: 1,
      importo: 120,
      data: oggiIso(),
      nota: null,
    });
    expect(modale.dismiss).toHaveBeenCalledWith({ id: 4 }, 'salvato');
  });

  it('rifiuta un regolamento verso sé stessi', async () => {
    const c = crea();
    c.form.patchValue({ daUtenteId: 1, aUtenteId: 1, importo: '10' });

    await c.salva();

    expect(c.errore()).toContain('diverse');
    expect(servizio.creaRegolamento).not.toHaveBeenCalled();
  });

  it('modifica un regolamento esistente', async () => {
    servizio.modificaRegolamento.mockResolvedValue({ id: 5 });
    const c = crea({
      regolamento: {
        id: 5,
        daUtenteId: 2,
        daNome: 'Anna',
        aUtenteId: 1,
        aNome: 'Mario',
        importo: 100,
        data: '2027-01-31',
        nota: 'Bonifico',
        creatoDaUtenteId: 2,
        creatoDaNome: 'Anna',
        creatoIl: '',
        modificatoIl: '',
      },
    });
    c.form.controls.importo.setValue('120');

    await c.salva();

    expect(servizio.modificaRegolamento).toHaveBeenCalledWith(
      5,
      expect.objectContaining({ importo: 120, nota: 'Bonifico' }),
    );
  });
});
