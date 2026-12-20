import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import type { ComponentFixture } from '@angular/core/testing';
import { TestBed } from '@angular/core/testing';
import { ModalController } from '@ionic/angular';
import { vi } from 'vitest';

import type { Utenza } from '../core/modelli';
import { campiConRicerca } from '../shared/lookup-ricerca/testing';

import { BollettaModaleComponent } from './bolletta-modale.component';
import { BolletteService } from './bollette.service';
import type { CampoLetto, DatiLetti } from './lettura/estrai-dati-bolletta';
import type { StatoLettura } from './lettura/lettura-bolletta.service';
import { CARICA_PDFJS, LetturaBollettaService } from './lettura/lettura-bolletta.service';

const utenza = (
  id: number,
  nome: string,
  tipo: Utenza['tipo'],
  unitaMisura: Utenza['unitaMisura'],
  attiva = true,
): Utenza => ({
  id,
  nome,
  tipo,
  fornitoreId: null,
  fornitoreNome: null,
  codiceFornitura: null,
  unitaMisura,
  modalitaPagamentoId: null,
  modalitaPagamentoNome: null,
  attiva,
  pagamentoAutomatico: false,
});

const UTENZE = [
  utenza(1, 'Luce casa', 'Luce', 'kWh'),
  utenza(2, 'Fibra', 'Internet', 'Nessuna'),
  utenza(3, 'Vecchia luce', 'Luce', 'kWh', false),
];

describe('BollettaModaleComponent', () => {
  const servizio = { crea: vi.fn(), modifica: vi.fn() };
  const modale = { dismiss: vi.fn().mockResolvedValue(true) };

  beforeEach(() => {
    vi.clearAllMocks();
    TestBed.configureTestingModule({
      imports: [BollettaModaleComponent],
      providers: [
        { provide: BolletteService, useValue: servizio },
        { provide: ModalController, useValue: modale },
      ],
    });
  });

  function crea() {
    const fixture = TestBed.createComponent(BollettaModaleComponent);
    fixture.componentRef.setInput('utenze', UTENZE);
    fixture.detectChanges();
    return fixture.componentInstance;
  }

  it('Indicazione nell\'elenco: nel dettaglio di una bolletta generata compare "Da ricorrenza: <nome>"', () => {
    const fixture = TestBed.createComponent(BollettaModaleComponent);
    fixture.componentRef.setInput('utenze', UTENZE);
    fixture.componentRef.setInput('bolletta', {
      id: 9,
      utenzaId: UTENZE[1].id,
      numeroDocumento: null,
      dataEmissione: null,
      periodoDal: '2027-02-01',
      periodoAl: '2027-02-28',
      consumo: null,
      importo: 29.9,
      dataScadenza: '2027-02-01',
      dataPagamento: null,
      note: null,
      movimentoRicorrenteId: 4,
      movimentoRicorrenteNome: 'Internet',
    } as never);
    fixture.detectChanges();

    const nota = fixture.nativeElement.querySelector('.da-ricorrenza') as HTMLElement | null;
    expect(nota?.textContent).toContain('Da ricorrenza: Internet');
  });

  describe('conguaglio', () => {
    const compila = (componente: BollettaModaleComponent, importo: string): void =>
      componente.form.patchValue({
        utenzaId: 1,
        importo,
        periodoDal: '2027-01-01',
        periodoAl: '2027-01-31',
        dataScadenza: '2027-02-20',
      });

    function conModulo() {
      const fixture = TestBed.createComponent(BollettaModaleComponent);
      fixture.componentRef.setInput('utenze', UTENZE);
      fixture.detectChanges();
      const el = fixture.nativeElement as HTMLElement;
      return {
        fixture,
        componente: fixture.componentInstance,
        campoQuota: () => el.querySelector('ion-input.quota-conguaglio'),
      };
    }

    beforeEach(() => servizio.crea.mockResolvedValue({ id: 1 }));

    it('il campo quota compare solo col toggle attivo e la quota viene inviata', async () => {
      const { fixture, componente, campoQuota } = conModulo();
      compila(componente, '300');
      expect(campoQuota()).toBeNull();

      componente.form.controls.conguaglio.setValue(true);
      fixture.detectChanges();
      expect(campoQuota()).not.toBeNull();

      componente.form.controls.quotaConguaglio.setValue('120');
      await componente.salva();

      expect(servizio.crea).toHaveBeenCalledWith(expect.objectContaining({ conguaglio: true, quotaConguaglio: 120 }));
    });

    it.each(['100', '120'])(
      'una quota positiva di %s su 100 € blocca il salvataggio e mostra il messaggio',
      async (quota) => {
        const { fixture, componente } = conModulo();
        compila(componente, '100');
        componente.form.controls.conguaglio.setValue(true);
        componente.form.controls.quotaConguaglio.setValue(quota);
        fixture.detectChanges();

        await componente.salva();
        fixture.detectChanges();

        expect(servizio.crea).not.toHaveBeenCalled();
        expect((fixture.nativeElement as HTMLElement).querySelector('.quota-troppo-alta')?.textContent).toContain(
          "minore dell'importo",
        );
      },
    );

    it('quota negativa anche oltre l’importo e quota minore restano accettate', async () => {
      const { componente } = conModulo();
      compila(componente, '100');
      componente.form.controls.conguaglio.setValue(true);

      componente.form.controls.quotaConguaglio.setValue('-150');
      await componente.salva();
      componente.form.controls.quotaConguaglio.setValue('99,99');
      await componente.salva();

      expect(servizio.crea).toHaveBeenCalledTimes(2);
    });

    it('con importo negativo il toggle è attivo e bloccato, poi torna alla scelta di prima', async () => {
      const { componente } = conModulo();
      compila(componente, '-20');

      expect(componente.form.controls.conguaglio.disabled).toBe(true);
      expect(componente.form.controls.conguaglio.value).toBe(true);
      await componente.salva();
      expect(servizio.crea).toHaveBeenCalledWith(expect.objectContaining({ conguaglio: true, quotaConguaglio: null }));

      componente.form.controls.importo.setValue('20');
      expect(componente.form.controls.conguaglio.disabled).toBe(false);
      expect(componente.form.controls.conguaglio.value).toBe(false);
    });

    it('togliendo il conguaglio la quota non viene inviata, anche se non valida', async () => {
      const { componente } = conModulo();
      compila(componente, '100');
      componente.form.controls.conguaglio.setValue(true);
      componente.form.controls.quotaConguaglio.setValue('0');
      expect(componente.form.invalid).toBe(true);

      componente.form.controls.conguaglio.setValue(false);
      await componente.salva();

      expect(servizio.crea).toHaveBeenCalledWith(expect.objectContaining({ conguaglio: false, quotaConguaglio: null }));
    });
  });

  it('propone solo le utenze attive', () => {
    expect(
      crea()
        .utenzeProposte()
        .map((u) => u.nome),
    ).toEqual(['Luce casa', 'Fibra']);
  });

  it("calcola il costo unitario mentre si scrive, con l'unità dell'utenza", () => {
    const c = crea();
    c.form.patchValue({ utenzaId: 1, importo: '118,60', consumo: '420' });

    expect(c.unita()).toBe('kWh');
    expect(c.costoUnitario()).toBe(0.2824);

    c.form.patchValue({ consumo: '' });
    expect(c.costoUnitario()).toBeNull();
  });

  it('per le utenze a canone non chiede il consumo', () => {
    const c = crea();
    c.form.patchValue({ utenzaId: 2 });

    expect(c.unita()).toBe('');
  });

  it('salva un conguaglio a credito con importo negativo', async () => {
    servizio.crea.mockResolvedValue({ id: 9, avvisi: [] });
    const c = crea();
    c.form.patchValue({
      utenzaId: 1,
      importo: '-35,20',
      consumo: '420',
      periodoDal: '2026-11-01',
      periodoAl: '2026-12-31',
      dataScadenza: '2027-01-20',
      numeroDocumento: '  ',
    });

    expect(c.aCredito()).toBe(true);
    await c.salva();

    expect(servizio.crea).toHaveBeenCalledWith(
      expect.objectContaining({ utenzaId: 1, importo: -35.2, consumo: 420, numeroDocumento: null }),
    );
    expect(modale.dismiss).toHaveBeenCalledWith({ id: 9, avvisi: [] }, 'salvata');
  });

  it('non salva con il periodo rovesciato', async () => {
    const c = crea();
    c.form.patchValue({
      utenzaId: 1,
      importo: '10',
      periodoDal: '2026-12-31',
      periodoAl: '2026-11-01',
      dataScadenza: '2027-01-20',
    });

    await c.salva();

    expect(c.errore()).toContain('periodo');
    expect(servizio.crea).not.toHaveBeenCalled();
  });

  it('ricerca attiva solo sui campi di anagrafica', () => {
    const fixture = TestBed.createComponent(BollettaModaleComponent);
    fixture.componentRef.setInput('utenze', UTENZE);
    fixture.detectChanges();

    expect(campiConRicerca(fixture)).toEqual(['utenzaId']);
  });
});

describe('BollettaModaleComponent: lettura da documento', () => {
  const servizio = { crea: vi.fn(), modifica: vi.fn() };
  const modale = { dismiss: vi.fn().mockResolvedValue(true) };

  const campo = <T>(valore: T): CampoLetto<T> => ({ valore, affidabilita: 'alta' });
  const nessuno = (): DatiLetti => ({
    numeroDocumento: null,
    dataEmissione: null,
    periodoDal: null,
    periodoAl: null,
    consumo: null,
    importo: null,
    dataScadenza: null,
  });
  const completo = (): DatiLetti => ({
    numeroDocumento: campo('2026/123456'),
    dataEmissione: campo('2027-01-10'),
    periodoDal: campo('2026-11-01'),
    periodoAl: campo('2026-12-31'),
    consumo: campo(420),
    importo: campo(118.6),
    dataScadenza: campo('2027-01-20'),
  });

  /** Servizio di lettura simulato, con gli stessi segnali di quello vero. */
  const lettura = {
    stato: signal<StatoLettura>('inattivo'),
    avanzamento: signal(0),
    messaggio: signal<string | null>(null),
    leggi: vi.fn(),
    annulla: vi.fn(),
    azzera: vi.fn(),
  };

  const pdf = new File(['%PDF'], 'bolletta.pdf', { type: 'application/pdf' });
  const eventoFile = (file: File | null) =>
    ({ target: { files: file ? [file] : [], value: 'C:\\fakepath\\x' } }) as unknown as Event;

  beforeEach(() => {
    vi.clearAllMocks();
    lettura.stato.set('inattivo');
    lettura.avanzamento.set(0);
    lettura.messaggio.set(null);
    lettura.leggi.mockImplementation(async () => {
      lettura.stato.set('ok');
      return { dati: completo(), utenza: UTENZE[0] };
    });
    TestBed.configureTestingModule({
      imports: [BollettaModaleComponent],
      providers: [
        { provide: BolletteService, useValue: servizio },
        { provide: ModalController, useValue: modale },
        { provide: LetturaBollettaService, useValue: lettura },
      ],
    });
  });

  function crea(bolletta: unknown = null) {
    const fixture = TestBed.createComponent(BollettaModaleComponent);
    fixture.componentRef.setInput('utenze', UTENZE);
    if (bolletta) {
      fixture.componentRef.setInput('bolletta', bolletta);
    }
    fixture.detectChanges();
    return fixture;
  }

  const testo = (fixture: ComponentFixture<BollettaModaleComponent>) =>
    (fixture.nativeElement as HTMLElement).textContent ?? '';

  it('in creazione mostra le azioni "Scansiona con la fotocamera" e "Carica PDF" con i due selettori file', () => {
    const fixture = crea();
    const pagina = fixture.nativeElement as HTMLElement;

    expect(testo(fixture)).toContain('Scansiona con la fotocamera');
    expect(testo(fixture)).toContain('Carica PDF');
    const [fotocamera, documento] = Array.from(pagina.querySelectorAll<HTMLInputElement>('input[type=file]'));
    expect(fotocamera.getAttribute('capture')).toBe('environment');
    expect(fotocamera.accept).toBe('image/*');
    expect(documento.accept).toBe('application/pdf,image/*');
    expect(testo(fixture)).toContain('luce uniforme');
  });

  it('in modifica di una bolletta esistente le azioni di lettura sono nascoste', () => {
    const fixture = crea({
      id: 9,
      utenzaId: 1,
      numeroDocumento: null,
      dataEmissione: null,
      periodoDal: '2027-02-01',
      periodoAl: '2027-02-28',
      consumo: null,
      importo: 29.9,
      dataScadenza: '2027-02-01',
      dataPagamento: null,
      note: null,
    });

    expect(testo(fixture)).not.toContain('Scansiona con la fotocamera');
    expect(testo(fixture)).not.toContain('Carica PDF');
    expect((fixture.nativeElement as HTMLElement).querySelector('input[type=file]')).toBeNull();
  });

  it('precompila il modulo, evidenzia i campi letti e riassume quanti ne ha compilati', async () => {
    const fixture = crea();
    const c = fixture.componentInstance;
    await c.documentoScelto(eventoFile(pdf));
    fixture.detectChanges();

    expect(lettura.leggi).toHaveBeenCalledWith(pdf, UTENZE);
    expect(c.form.getRawValue()).toEqual(
      expect.objectContaining({
        utenzaId: 1,
        importo: '118,60',
        dataScadenza: '2027-01-20',
        periodoDal: '2026-11-01',
        periodoAl: '2026-12-31',
        consumo: '420',
        numeroDocumento: '2026/123456',
        dataEmissione: '2027-01-10',
      }),
    );
    expect(c.letto('importo')).toBe(true);
    expect((fixture.nativeElement as HTMLElement).querySelectorAll('ion-item.letto').length).toBe(8);
    // L'evidenziazione non è solo colore: icona e testo per i lettori di schermo.
    expect(testo(fixture)).toContain('letto dal documento');
    expect(testo(fixture)).toContain('Letti 8 campi: controlla prima di salvare.');
    expect(servizio.crea).not.toHaveBeenCalled();
  });

  it('non sostituisce i valori già inseriti dall’utente', async () => {
    const fixture = crea();
    const c = fixture.componentInstance;
    c.form.patchValue({ utenzaId: 2, importo: '50' });

    await c.documentoScelto(eventoFile(pdf));

    expect(c.form.controls.importo.value).toBe('50');
    expect(c.form.controls.utenzaId.value).toBe(2);
    expect(c.letto('importo')).toBe(false);
    expect(c.letto('utenzaId')).toBe(false);
    expect(c.form.controls.dataScadenza.value).toBe('2027-01-20');
  });

  it('un conguaglio a credito letto diventa un importo negativo', async () => {
    lettura.leggi.mockResolvedValue({ dati: { ...nessuno(), importo: campo(-45.2) }, utenza: null });
    const c = crea().componentInstance;
    await c.documentoScelto(eventoFile(pdf));

    expect(c.form.controls.importo.value).toBe('-45,20');
  });

  it('se l’utente corregge un valore letto, il campo perde l’evidenziazione', async () => {
    const fixture = crea();
    const c = fixture.componentInstance;
    await c.documentoScelto(eventoFile(pdf));
    expect(c.letto('importo')).toBe(true);

    c.form.controls.importo.setValue('120,00');
    fixture.detectChanges();

    expect(c.letto('importo')).toBe(false);
    expect(c.letto('dataScadenza')).toBe(true);
  });

  it('le stesse validazioni di una compilazione manuale restano attive sui dati letti', async () => {
    lettura.leggi.mockResolvedValue({
      dati: { ...nessuno(), periodoDal: campo('2026-12-31'), periodoAl: campo('2026-11-01'), importo: campo(10) },
      utenza: UTENZE[0],
    });
    const c = crea().componentInstance;
    c.form.patchValue({ dataScadenza: '2027-01-20' });
    await c.documentoScelto(eventoFile(pdf));

    await c.salva();

    expect(c.errore()).toContain('periodo');
    expect(servizio.crea).not.toHaveBeenCalled();
  });

  it('il salvataggio contiene solo i campi del modulo, mai il documento né il testo letto', async () => {
    servizio.crea.mockResolvedValue({ id: 1, avvisi: [] });
    const c = crea().componentInstance;
    await c.documentoScelto(eventoFile(pdf));

    await c.salva();

    const richiesta = servizio.crea.mock.calls[0][0] as Record<string, unknown>;
    expect(Object.keys(richiesta).sort()).toEqual(
      [
        'utenzaId',
        'conguaglio',
        'quotaConguaglio',
        'periodoDal',
        'periodoAl',
        'importo',
        'dataScadenza',
        'consumo',
        'numeroDocumento',
        'dataEmissione',
        'note',
      ].sort(),
    );
    expect(richiesta['importo']).toBe(118.6);
  });

  it('durante la lettura mostra avanzamento e "Annulla lettura", che interrompe la lettura', () => {
    lettura.stato.set('lettura');
    lettura.avanzamento.set(0.4);
    const fixture = crea();
    const pagina = fixture.nativeElement as HTMLElement;

    expect(pagina.querySelector('ion-progress-bar')).not.toBeNull();
    expect(testo(fixture)).toContain('Lettura in corso… 40%');
    const annulla = Array.from(pagina.querySelectorAll('ion-button')).find((b) =>
      b.textContent?.includes('Annulla lettura'),
    );
    annulla?.dispatchEvent(new Event('click'));

    expect(lettura.annulla).toHaveBeenCalled();
  });

  describe('messaggi', () => {
    it('file non supportato o troppo grande: mostra il motivo e lascia il modulo invariato', async () => {
      lettura.leggi.mockImplementation(async () => {
        lettura.stato.set('errore');
        lettura.messaggio.set('Il file è troppo grande: il limite è 20 MB.');
        return null;
      });
      const fixture = crea();
      await fixture.componentInstance.documentoScelto(eventoFile(pdf));
      fixture.detectChanges();

      expect(testo(fixture)).toContain('Il file è troppo grande: il limite è 20 MB.');
      expect(fixture.componentInstance.form.controls.importo.value).toBe('');
    });

    it('lettura fallita: mostra il messaggio e il modulo resta utilizzabile', async () => {
      lettura.leggi.mockImplementation(async () => {
        lettura.stato.set('errore');
        lettura.messaggio.set('Il PDF è protetto da password: non posso leggerlo. Compila i dati a mano.');
        return null;
      });
      const fixture = crea();
      await fixture.componentInstance.documentoScelto(eventoFile(pdf));
      fixture.detectChanges();

      expect(testo(fixture)).toContain('protetto da password');
      fixture.componentInstance.form.patchValue({ importo: '10' });
      expect(fixture.componentInstance.form.controls.importo.value).toBe('10');
    });

    it('nessun dato letto: avvisa e lascia il modulo invariato', async () => {
      lettura.leggi.mockImplementation(async () => {
        lettura.stato.set('vuoto');
        return { dati: nessuno(), utenza: null };
      });
      const fixture = crea();
      await fixture.componentInstance.documentoScelto(eventoFile(pdf));
      fixture.detectChanges();

      expect(testo(fixture)).toContain('Non ho trovato dati utili nel documento');
      expect(fixture.componentInstance.form.controls.importo.value).toBe('');
    });

    it('permesso della fotocamera negato o nessun file: suggerisce "Carica PDF"', async () => {
      const fixture = crea();
      await fixture.componentInstance.documentoScelto(eventoFile(null));
      fixture.detectChanges();

      expect(lettura.leggi).not.toHaveBeenCalled();
      expect(testo(fixture)).toContain('controlla il permesso');
      expect(testo(fixture)).toContain('«Carica PDF»');
    });

    it('alla chiusura del modale scarta la lettura in corso', () => {
      const fixture = crea();
      fixture.destroy();

      expect(lettura.azzera).toHaveBeenCalled();
    });
  });
});

describe('BollettaModaleComponent: privacy della lettura', () => {
  it('con il servizio vero, durante la lettura non parte alcuna richiesta HTTP', async () => {
    const documentoFinto = {
      numPages: 1,
      getPage: async () => ({
        getTextContent: async () => ({
          items: [
            {
              str: 'Fattura n. 2026/123456 Periodo dal 01/11/2026 al 31/12/2026 Consumo 420 kWh Totale da pagare € 118,60 Scadenza 20/01/2027',
              hasEOL: false,
            },
          ],
        }),
        cleanup: () => undefined,
      }),
    };
    TestBed.configureTestingModule({
      imports: [BollettaModaleComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: BolletteService, useValue: { crea: vi.fn(), modifica: vi.fn() } },
        { provide: ModalController, useValue: { dismiss: vi.fn() } },
        {
          provide: CARICA_PDFJS,
          useValue: async () => ({
            GlobalWorkerOptions: {},
            getDocument: () => ({ promise: Promise.resolve(documentoFinto), destroy: async () => undefined }),
          }),
        },
      ],
    });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(BollettaModaleComponent);
    fixture.componentRef.setInput('utenze', UTENZE);
    fixture.detectChanges();

    await fixture.componentInstance.documentoScelto({
      target: { files: [new File(['%PDF'], 'b.pdf', { type: 'application/pdf' })], value: '' },
    } as unknown as Event);

    expect(fixture.componentInstance.form.controls.importo.value).toBe('118,60');
    http.expectNone(() => true);
  });
});
