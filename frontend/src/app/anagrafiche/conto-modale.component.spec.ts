import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { ModalController } from '@ionic/angular';
import { vi } from 'vitest';

import { AbitazioniService } from '../abitazioni/abitazioni.service';
import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { Conto, Membro } from '../core/modelli';

import { ContiService } from './conti.service';
import { ContoModaleComponent } from './conto-modale.component';

const membro = (utenteId: number, nome: string, sonoIo = false): Membro => ({
  id: utenteId * 10,
  utenteId,
  nome,
  email: `${nome.toLowerCase()}@example.com`,
  ruolo: 'Membro',
  sonoIo,
});

const MEMBRI = [membro(1, 'Mario', true), membro(2, 'Anna')];

const conto = (dati: Partial<Conto> = {}): Conto => ({
  id: 5,
  nome: 'Conto Luca',
  istituto: 'BancaX',
  intestatari: [{ utenteId: 3, nome: 'Luca' }],
  saldoIniziale: 100,
  dataSaldoIniziale: '2027-01-01',
  icona: null,
  ordine: 0,
  attivo: true,
  modalita: [{ id: 8, nome: 'Bonifico', tipo: 'Conto', attiva: true }],
  ...dati,
});

describe('ContoModaleComponent', () => {
  const servizio = { crea: vi.fn(), modifica: vi.fn() };
  const modale = { dismiss: vi.fn().mockResolvedValue(true) };
  const abitazioni = { membri: vi.fn() };

  beforeEach(() => {
    vi.clearAllMocks();
    abitazioni.membri.mockResolvedValue(MEMBRI);
    TestBed.configureTestingModule({
      imports: [ContoModaleComponent],
      providers: [
        { provide: ContiService, useValue: servizio },
        { provide: ModalController, useValue: modale },
        { provide: AbitazioniService, useValue: abitazioni },
        { provide: AbitazioneCorrenteService, useValue: { abitazioneId: () => 7 } },
      ],
    });
  });

  async function crea(input: { conto?: Conto } = {}): Promise<ComponentFixture<ContoModaleComponent>> {
    const fixture = TestBed.createComponent(ContoModaleComponent);
    if (input.conto) fixture.componentRef.setInput('conto', input.conto);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  it('Nome mancante: non salva e segnala il campo', async () => {
    const componente = (await crea()).componentInstance;
    componente.form.patchValue({ nome: '   ' });

    await componente.salva();

    expect(componente.form.controls.nome.invalid).toBe(true);
    expect(servizio.crea).not.toHaveBeenCalled();
  });

  it('Conto cointestato: invia gli intestatari scelti tra i membri e chiude con ruolo salvato', async () => {
    servizio.crea.mockResolvedValue({ id: 9 });
    const componente = (await crea()).componentInstance;
    componente.form.patchValue({
      nome: ' Conto famiglia ',
      istituto: '',
      intestatariUtenteIds: [1, 2],
      saldoIniziale: -200,
    });

    await componente.salva();

    expect(abitazioni.membri).toHaveBeenCalledWith(7);
    expect(servizio.crea).toHaveBeenCalledWith({
      nome: 'Conto famiglia',
      istituto: null,
      intestatariUtenteIds: [1, 2],
      saldoIniziale: -200,
      dataSaldoIniziale: null,
      icona: null,
      attivo: null,
    });
    expect(modale.dismiss).toHaveBeenCalledWith({ id: 9 }, 'salvato');
  });

  it('Campo intestatari senza creazione: solo membri, nessun «+ Nuovo…»', async () => {
    const el = (await crea()).nativeElement as HTMLElement;

    const opzioni = Array.from(el.querySelectorAll('ion-select.intestatari ion-select-option')).map((o) =>
      o.textContent?.trim(),
    );
    expect(opzioni).toEqual(['Mario (io)', 'Anna']);
  });

  it('Ex membro intestatario: resta proposto e selezionato in modifica', async () => {
    servizio.modifica.mockResolvedValue({ id: 5 });
    const fixture = await crea({ conto: conto() });
    const componente = fixture.componentInstance;

    expect(componente.intestatariProponibili().map((o) => o.nome)).toEqual(['Mario (io)', 'Anna', 'Luca (ex membro)']);
    expect(componente.form.controls.intestatariUtenteIds.value).toEqual([3]);

    await componente.salva();

    expect(servizio.modifica).toHaveBeenCalledWith(
      5,
      expect.objectContaining({ nome: 'Conto Luca', istituto: 'BancaX', intestatariUtenteIds: [3], attivo: true }),
    );
  });

  it('mostra in sola lettura le modalità collegate', async () => {
    const el = (await crea({ conto: conto() })).nativeElement as HTMLElement;

    expect(el.querySelector('.modalita-collegate')?.textContent).toContain('Bonifico');
    expect(el.querySelector('.modalita-collegate ion-select, .modalita-collegate ion-input')).toBeNull();
  });
});
