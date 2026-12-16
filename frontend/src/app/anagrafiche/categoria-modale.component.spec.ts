import { TestBed } from '@angular/core/testing';
import { ModalController } from '@ionic/angular';
import { vi } from 'vitest';

import type { Categoria, Fornitore, ModalitaPagamento } from '../core/modelli';
import { campiConRicerca } from '../shared/lookup-ricerca/testing';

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
  fornitoreId: null,
  fornitoreNome: null,
  soglie: [],
  importoNascosto: false,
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

  function creaFixture(
    input: {
      categoria?: Categoria;
      tipo?: 'Entrata' | 'Uscita';
      modalita?: ModalitaPagamento[];
      fornitori?: Fornitore[];
    } = {},
  ) {
    const fixture = TestBed.createComponent(CategoriaModaleComponent);
    if (input.categoria) fixture.componentRef.setInput('categoria', input.categoria);
    if (input.tipo) fixture.componentRef.setInput('tipo', input.tipo);
    if (input.modalita) fixture.componentRef.setInput('modalita', input.modalita);
    if (input.fornitori) fixture.componentRef.setInput('fornitori', input.fornitori);
    fixture.detectChanges();
    return fixture;
  }

  function crea(input: Parameters<typeof creaFixture>[0] = {}) {
    return creaFixture(input).componentInstance;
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
      contoId: null,
      contoNome: null,
      intestatarioUnicoContoId: null,
      utilizzabilePerEntrate: true,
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

  describe('fornitore abituale', () => {
    const fornitore = (id: number, nome: string, attiva = true): Fornitore => ({ id, nome, note: null, attiva });
    const FORNITORI = [fornitore(1, 'Esselunga', false), fornitore(2, 'Lidl'), fornitore(3, 'Vecchio negozio', false)];
    const SPESA: Categoria = {
      ...UTENZE,
      id: 6,
      nome: 'Spesa alimentare',
      diSistema: false,
      fornitoreId: 1,
      fornitoreNome: 'Esselunga',
    };

    it('Modulo della categoria: sotto la modalità abituale c\'è "Fornitore abituale" con gli attivi e "Nessuno"', () => {
      const fixture = creaFixture({ fornitori: FORNITORI });
      const el = fixture.nativeElement as HTMLElement;

      const selettori = Array.from(el.querySelectorAll('ion-select'));
      const modalita = selettori.findIndex((s) => s.classList.contains('modalita-abituale'));
      expect(selettori[modalita + 1].classList).toContain('fornitore-abituale');
      expect(selettori[modalita + 1].getAttribute('label')).toBe('Fornitore abituale');
      const opzioni = Array.from(el.querySelectorAll('ion-select.fornitore-abituale ion-select-option')).map((o) =>
        o.textContent?.trim(),
      );
      expect(opzioni).toEqual(['Nessuno', 'Lidl', '+ Nuovo…']);
      expect(fixture.componentInstance.form.controls.fornitoreId.value).toBeNull();
    });

    it('in modifica propone anche il fornitore già associato, se disattivato', () => {
      const componente = crea({ categoria: SPESA, fornitori: FORNITORI });

      expect(componente.fornitoriProposti().map((f) => f.nome)).toEqual(['Esselunga', 'Lidl']);
      expect(componente.form.controls.fornitoreId.value).toBe(1);
    });

    it('salva il fornitore scelto, o null per "Nessuno"', async () => {
      servizio.modifica.mockResolvedValue({ id: 6 });
      servizio.crea.mockResolvedValue({ id: 9 });
      const componente = crea({ categoria: SPESA, fornitori: FORNITORI });

      componente.form.controls.fornitoreId.setValue(2);
      await componente.salva();
      expect(servizio.modifica).toHaveBeenLastCalledWith(6, expect.objectContaining({ fornitoreId: 2 }));

      componente.form.controls.fornitoreId.setValue(null);
      await componente.salva();
      expect(servizio.modifica).toHaveBeenLastCalledWith(6, expect.objectContaining({ fornitoreId: null }));

      const nuova = crea({ fornitori: FORNITORI });
      nuova.form.controls.nome.setValue('Animali');
      nuova.form.controls.fornitoreId.setValue(2);
      await nuova.salva();
      expect(servizio.crea).toHaveBeenCalledWith(expect.objectContaining({ nome: 'Animali', fornitoreId: 2 }));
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

  describe('importo nascosto', () => {
    const STIPENDIO: Categoria = {
      ...UTENZE,
      id: 7,
      nome: 'Stipendio',
      tipo: 'Entrata',
      diSistema: false,
      importoNascosto: true,
    };

    it('Modulo della categoria: sotto il fornitore abituale c\'è "Nascondi importo nell\'elenco movimenti"', () => {
      const fixture = creaFixture({ tipo: 'Entrata' });
      const el = fixture.nativeElement as HTMLElement;

      const voci = Array.from(el.querySelectorAll('ion-item'));
      const fornitore = voci.findIndex((i) => i.querySelector('ion-select.fornitore-abituale'));
      const toggle = voci[fornitore + 1].querySelector('ion-toggle.importo-nascosto');
      expect(toggle?.textContent?.trim()).toBe("Nascondi importo nell'elenco movimenti");
      expect(fixture.componentInstance.form.controls.importoNascosto.value).toBe(false);
    });

    it('in modifica il toggle segue la categoria, anche per le uscite', () => {
      expect(crea({ categoria: STIPENDIO }).form.controls.importoNascosto.value).toBe(true);
      expect(crea({ categoria: UTENZE }).form.controls.importoNascosto.value).toBe(false);
      expect(
        creaFixture({ categoria: UTENZE }).nativeElement.querySelector('ion-toggle.importo-nascosto'),
      ).not.toBeNull();
    });

    it('invia importoNascosto vero o falso nella richiesta', async () => {
      servizio.modifica.mockResolvedValue({ id: 7 });
      servizio.crea.mockResolvedValue({ id: 9 });
      const modifica = crea({ categoria: STIPENDIO });

      await modifica.salva();
      expect(servizio.modifica).toHaveBeenLastCalledWith(7, expect.objectContaining({ importoNascosto: true }));

      modifica.form.controls.importoNascosto.setValue(false);
      await modifica.salva();
      expect(servizio.modifica).toHaveBeenLastCalledWith(7, expect.objectContaining({ importoNascosto: false }));

      const nuova = crea({ tipo: 'Entrata' });
      nuova.form.controls.nome.setValue('Regali');
      nuova.form.controls.importoNascosto.setValue(true);
      await nuova.salva();
      expect(servizio.crea).toHaveBeenLastCalledWith(expect.objectContaining({ importoNascosto: true }));
    });
  });

  it('ricerca attiva solo sui campi di anagrafica', () => {
    const fixture = creaFixture();

    expect(campiConRicerca(fixture)).toEqual(['modalitaPagamentoId', 'fornitoreId']);
  });
});
