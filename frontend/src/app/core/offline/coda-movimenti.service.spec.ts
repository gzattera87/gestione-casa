import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { IDBFactory } from 'fake-indexeddb';
import { vi } from 'vitest';

import { AuthService } from '../auth.service';
import type { MovimentoRichiesta } from '../modelli';

import { ArchivioUtenteService, INDEXED_DB, STORE_CODA } from './archivio-locale';
import { CodaMovimentiService } from './coda-movimenti.service';

const ANTEPRIMA = {
  categoriaNome: 'Spesa alimentare',
  modalitaNome: 'Contanti',
  modalitaDestinazioneNome: null,
  abitazioneNome: 'Casa Milano',
};

const uscita = (
  chiaveClient: string,
  importo: number,
  data = '2027-01-10',
): MovimentoRichiesta & { chiaveClient: string } => ({
  tipo: 'Uscita',
  data,
  importo,
  categoriaId: 1,
  modalitaPagamentoId: 10,
  modalitaDestinazioneId: null,
  descrizione: null,
  chiaveClient,
});

describe('CodaMovimentiService', () => {
  let coda: CodaMovimentiService;
  const utente = signal<{ uid: string } | null>({ uid: 'mario' });

  beforeEach(() => {
    utente.set({ uid: 'mario' });
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: { utente, pronto: Promise.resolve() } },
        { provide: INDEXED_DB, useValue: new IDBFactory() },
      ],
    });
    coda = TestBed.inject(CodaMovimentiService);
  });

  async function salvateSulDispositivo(): Promise<{ chiaveClient: string; richiesta: MovimentoRichiesta }[]> {
    const archivio = await TestBed.inject(ArchivioUtenteService).archivio();
    return archivio!.tutti(STORE_CODA);
  }

  it('accoda in ordine di inserimento, sul dispositivo e nel signal', async () => {
    await coda.accoda(7, uscita('b', 10), ANTEPRIMA);
    await coda.accoda(7, uscita('a', 20), ANTEPRIMA);

    expect(coda.numero()).toBe(2);
    expect(coda.operazioni().map((o) => o.chiaveClient)).toEqual(['b', 'a']);
    expect(coda.operazioni()[0]).toMatchObject({ abitazioneId: 7, stato: 'InAttesa', tentativi: 0 });
    expect((await salvateSulDispositivo()).map((o) => o.chiaveClient)).toEqual(['b', 'a']);
  });

  it('Modifica prima dell’invio: stessa chiave, importo corretto, una sola operazione', async () => {
    await coda.accoda(7, uscita('k', 45.3), ANTEPRIMA);

    await coda.aggiorna('k', { ...uscita('altra', 54.3) }, ANTEPRIMA);

    const salvate = await salvateSulDispositivo();
    expect(salvate).toHaveLength(1);
    expect(salvate[0].richiesta).toMatchObject({ importo: 54.3, chiaveClient: 'k' });
    expect(coda.operazioni()[0].richiesta.importo).toBe(54.3);
  });

  it('una correzione rimette in attesa un movimento da correggere', async () => {
    const op = await coda.accoda(7, uscita('k', 10), ANTEPRIMA);
    await coda.salva({ ...op, stato: 'DaCorreggere', errore: { status: 400, messaggio: 'x' }, tentativi: 3 });

    await coda.aggiorna('k', uscita('k', 11), ANTEPRIMA);

    expect(coda.operazioni()[0]).toMatchObject({ stato: 'InAttesa', errore: undefined, tentativi: 0 });
  });

  it('Eliminazione prima dell’invio: il movimento sparisce dalla coda', async () => {
    await coda.accoda(7, uscita('k', 10), ANTEPRIMA);

    await coda.elimina('k');

    expect(coda.numero()).toBe(0);
    expect(await salvateSulDispositivo()).toEqual([]);
  });

  it('non modifica né elimina un movimento in invio', async () => {
    const op = await coda.accoda(7, uscita('k', 10), ANTEPRIMA);
    await coda.salva({ ...op, stato: 'InInvio' });

    await expect(coda.elimina('k')).rejects.toThrow('in invio');
    await expect(coda.aggiorna('k', uscita('k', 1), ANTEPRIMA)).rejects.toThrow('in invio');
    expect(coda.numero()).toBe(1);
  });

  it('elenca i movimenti di un mese di un’abitazione', async () => {
    await coda.accoda(7, uscita('gen', 1, '2027-01-31'), ANTEPRIMA);
    await coda.accoda(7, uscita('feb', 1, '2027-02-01'), ANTEPRIMA);
    await coda.accoda(9, uscita('altra', 1, '2027-01-15'), ANTEPRIMA);

    expect(coda.delMese(7, 2027, 1).map((o) => o.chiaveClient)).toEqual(['gen']);
  });

  it('ricarica la coda dell’utente corrente', async () => {
    await coda.accoda(7, uscita('di-mario', 1), ANTEPRIMA);

    utente.set({ uid: 'anna' });
    await coda.carica();
    expect(coda.numero()).toBe(0);

    utente.set({ uid: 'mario' });
    await coda.carica();
    expect(coda.operazioni().map((o) => o.chiaveClient)).toEqual(['di-mario']);
  });

  it('chiede la persistenza dello storage alla prima scrittura', async () => {
    const persist = vi.fn().mockResolvedValue(true);
    Object.defineProperty(navigator, 'storage', { value: { persist }, configurable: true });

    await coda.accoda(7, uscita('a', 1), ANTEPRIMA);
    await coda.accoda(7, uscita('b', 1), ANTEPRIMA);

    expect(persist).toHaveBeenCalledTimes(1);
  });
});
