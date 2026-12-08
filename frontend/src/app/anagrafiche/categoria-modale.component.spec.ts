import { TestBed } from '@angular/core/testing';
import { ModalController } from '@ionic/angular';
import { vi } from 'vitest';

import type { Categoria, ModalitaPagamento } from '../core/modelli';

import { CategoriaModaleComponent } from './categoria-modale.component';
import { CategorieService } from './categorie.service';

const UTENZE: Categoria = {
  id: 5,
  nome: 'Utenze',
  tipo: 'Uscita',
  icona: 'flash',
  colore: '#F9A825',
  ordine: 2,
  diSistema: true,
  attiva: true,
  modalitaPagamentoId: null,
  modalitaPagamentoNome: null,
  soglie: [],
};

describe('CategoriaModaleComponent', () => {
  const servizio = { crea: vi.fn(), modifica: vi.fn() };
  const modale = { dismiss: vi.fn().mockResolvedValue(true) };

  beforeEach(() => {
    vi.clearAllMocks();
    TestBed.configureTestingModule({
      imports: [CategoriaModaleComponent],
      providers: [
        { provide: CategorieService, useValue: servizio },
        { provide: ModalController, useValue: modale },
      ],
    });
  });

  function crea(input: { categoria?: Categoria; tipo?: 'Entrata' | 'Uscita'; modalita?: ModalitaPagamento[] } = {}) {
    const fixture = TestBed.createComponent(CategoriaModaleComponent);
    if (input.categoria) fixture.componentRef.setInput('categoria', input.categoria);
    if (input.tipo) fixture.componentRef.setInput('tipo', input.tipo);
    if (input.modalita) fixture.componentRef.setInput('modalita', input.modalita);
    fixture.detectChanges();
    return fixture.componentInstance;
  }

  it('non salva senza nome', async () => {
    const componente = crea();

    await componente.salva();

    expect(servizio.crea).not.toHaveBeenCalled();
    expect(componente.form.controls.nome.touched).toBe(true);
  });

  it('crea la categoria con il tipo proposto e chiude con ruolo salvata', async () => {
    servizio.crea.mockResolvedValue({ id: 9 });
    const componente = crea({ tipo: 'Entrata' });
    componente.form.controls.nome.setValue('  Regali ');

    await componente.salva();

    expect(servizio.crea).toHaveBeenCalledWith(
      expect.objectContaining({ nome: 'Regali', tipo: 'Entrata', attiva: null }),
    );
    expect(modale.dismiss).toHaveBeenCalledWith({ id: 9 }, 'salvata');
  });

  it('per una categoria di sistema blocca tipo e disattivazione', () => {
    const componente = crea({ categoria: UTENZE });

    expect(componente.form.controls.nome.value).toBe('Utenze');
    expect(componente.form.controls.tipo.disabled).toBe(true);
    expect(componente.form.controls.attiva.disabled).toBe(true);
  });

  it("mostra l'errore del server e resta aperta", async () => {
    const { HttpErrorResponse } = await import('@angular/common/http');
    servizio.crea.mockRejectedValue(
      new HttpErrorResponse({ status: 409, error: { detail: 'Esiste già una categoria "Casa".' } }),
    );
    const componente = crea();
    componente.form.controls.nome.setValue('Casa');

    await componente.salva();

    expect(componente.errore()).toBe('Esiste già una categoria "Casa".');
    expect(modale.dismiss).not.toHaveBeenCalled();
  });

  describe('modalità abituale', () => {
    const modalita = (id: number, nome: string, attiva = true): ModalitaPagamento => ({
      id,
      nome,
      tipo: 'Carta',
      titolareUtenteId: null,
      titolareNome: null,
      contoAddebitoId: null,
      saldoIniziale: 0,
      dataSaldoIniziale: null,
      icona: null,
      ordine: id,
      predefinita: false,
      attiva,
    });
    const MODALITA = [
      modalita(1, 'Conto corrente'),
      modalita(2, 'Bancomat', false),
      modalita(3, 'Vecchia carta', false),
    ];
    const SPESA: Categoria = {
      ...UTENZE,
      id: 6,
      nome: 'Spesa alimentare',
      diSistema: false,
      modalitaPagamentoId: 2,
      modalitaPagamentoNome: 'Bancomat',
    };

    it('propone le modalità attive più quella già associata, e "Nessuna"', () => {
      const componente = crea({ categoria: SPESA, modalita: MODALITA });

      expect(componente.modalitaProposte().map((m) => m.nome)).toEqual(['Conto corrente', 'Bancomat']);
      expect(componente.form.controls.modalitaPagamentoId.value).toBe(2);
    });

    it('in creazione propone solo le attive e parte da "Nessuna"', () => {
      const componente = crea({ modalita: MODALITA });

      expect(componente.modalitaProposte().map((m) => m.nome)).toEqual(['Conto corrente']);
      expect(componente.form.controls.modalitaPagamentoId.value).toBeNull();
    });

    it('invia la modalità scelta, o null per "Nessuna"', async () => {
      servizio.modifica.mockResolvedValue({ id: 6 });
      const componente = crea({ categoria: SPESA, modalita: MODALITA });

      componente.form.controls.modalitaPagamentoId.setValue(1);
      await componente.salva();
      expect(servizio.modifica).toHaveBeenLastCalledWith(6, expect.objectContaining({ modalitaPagamentoId: 1 }));

      componente.form.controls.modalitaPagamentoId.setValue(null);
      await componente.salva();
      expect(servizio.modifica).toHaveBeenLastCalledWith(6, expect.objectContaining({ modalitaPagamentoId: null }));
    });
  });

  describe('soglie di spesa', () => {
    const conSoglie = (n: number): Categoria => ({
      ...UTENZE,
      id: 6,
      nome: 'Spesa alimentare',
      diSistema: false,
      soglie: Array.from({ length: n }, (_, i) => ({
        id: 20 + i,
        periodo: 'Mensile' as const,
        importo: 100 * (i + 1),
        percentualeAvviso: 80,
      })),
    });

    function testoAggiungi(el: HTMLElement): HTMLIonItemElement {
      return el.querySelector<HTMLIonItemElement>('ion-item.aggiungi-soglia')!;
    }

    it('"Aggiungi soglia" propone una soglia Mensile con avviso all\'80% e importo da inserire', () => {
      const fixture = TestBed.createComponent(CategoriaModaleComponent);
      fixture.detectChanges();
      const componente = fixture.componentInstance;

      testoAggiungi(fixture.nativeElement).click();
      fixture.detectChanges();

      expect(componente.form.controls.soglie.length).toBe(1);
      expect(componente.form.controls.soglie.at(0).getRawValue()).toEqual({
        id: null,
        periodo: 'Mensile',
        importo: '',
        percentualeAvviso: '80',
      });
      expect(componente.form.controls.soglie.at(0).controls.importo.invalid).toBe(true);
      expect(fixture.nativeElement.querySelectorAll('.soglia')).toHaveLength(1);
    });

    it('con quattro soglie "Aggiungi soglia" non è disponibile', () => {
      const fixture = TestBed.createComponent(CategoriaModaleComponent);
      fixture.componentRef.setInput('categoria', conSoglie(4));
      fixture.detectChanges();

      expect(testoAggiungi(fixture.nativeElement).disabled).toBe(true);
      fixture.componentInstance.aggiungiSoglia();
      expect(fixture.componentInstance.form.controls.soglie.length).toBe(4);

      fixture.componentInstance.rimuoviSoglia(0);
      fixture.detectChanges();
      expect(testoAggiungi(fixture.nativeElement).disabled).toBe(false);
    });

    it('per una categoria di entrata non mostra la sezione soglie', () => {
      const fixture = TestBed.createComponent(CategoriaModaleComponent);
      fixture.componentRef.setInput('categoria', { ...conSoglie(0), nome: 'Stipendio', tipo: 'Entrata' });
      fixture.detectChanges();

      expect(fixture.nativeElement.querySelector('section.soglie')).toBeNull();
    });

    it('passando a Entrata svuota le soglie e ne invia un elenco vuoto', async () => {
      servizio.modifica.mockResolvedValue({ id: 6 });
      const fixture = TestBed.createComponent(CategoriaModaleComponent);
      fixture.componentRef.setInput('categoria', conSoglie(2));
      fixture.detectChanges();
      const componente = fixture.componentInstance;
      expect(fixture.nativeElement.querySelectorAll('.soglia')).toHaveLength(2);

      componente.form.controls.tipo.setValue('Entrata');
      fixture.detectChanges();

      expect(componente.form.controls.soglie.length).toBe(0);
      expect(fixture.nativeElement.querySelector('section.soglie')).toBeNull();
      await componente.salva();
      expect(servizio.modifica).toHaveBeenCalledWith(6, expect.objectContaining({ tipo: 'Entrata', soglie: [] }));
    });

    it("invia le soglie con Id, importo letto all'italiana e percentuale numerica", async () => {
      servizio.modifica.mockResolvedValue({ id: 6 });
      const componente = crea({ categoria: conSoglie(1) });
      componente.aggiungiSoglia();
      componente.form.controls.soglie
        .at(1)
        .patchValue({ periodo: 'Annuale', importo: '3.000,50', percentualeAvviso: '90' });

      await componente.salva();

      expect(servizio.modifica).toHaveBeenCalledWith(
        6,
        expect.objectContaining({
          soglie: [
            { id: 20, periodo: 'Mensile', importo: 100, percentualeAvviso: 80 },
            { id: null, periodo: 'Annuale', importo: 3000.5, percentualeAvviso: 90 },
          ],
        }),
      );
    });

    it('non salva con una soglia non valida', async () => {
      const componente = crea({ categoria: conSoglie(1) });
      componente.form.controls.soglie.at(0).controls.percentualeAvviso.setValue('120');

      await componente.salva();

      expect(servizio.modifica).not.toHaveBeenCalled();
    });
  });
});
