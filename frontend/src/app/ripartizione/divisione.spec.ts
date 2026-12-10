import type { ModalitaPagamento } from '../core/modelli';

import { SOLDI_COMUNI, dividiResto, leggiQuota, propostaPagatore } from './divisione';

const modalita = (titolareUtenteId: number | null, intestatarioUnicoContoId: number | null = null) =>
  ({ titolareUtenteId, intestatarioUnicoContoId }) as ModalitaPagamento;

// Stessi casi di MovimentiRipartitiTests (backend): la regola è duplicata e deve restare allineata.
describe('propostaPagatore', () => {
  it('propone il titolare se è un membro attuale', () => {
    expect(propostaPagatore(modalita(2), [1, 2])).toBe(2);
  });

  it('senza titolare, o con un titolare che non è più membro, propone i soldi comuni', () => {
    expect(propostaPagatore(modalita(null), [1, 2])).toBe(SOLDI_COMUNI);
    expect(propostaPagatore(modalita(3), [1, 2])).toBe(SOLDI_COMUNI);
    expect(propostaPagatore(undefined, [1, 2])).toBe(SOLDI_COMUNI);
  });

  it('Modalità senza titolare su conto personale: propone l’unico intestatario del conto', () => {
    expect(propostaPagatore(modalita(null, 2), [1, 2])).toBe(2);
  });

  it('Modalità senza titolare su conto cointestato (nessun intestatario unico): soldi comuni', () => {
    expect(propostaPagatore(modalita(null, null), [1, 2])).toBe(SOLDI_COMUNI);
  });

  it('Titolare della modalità prevale sul conto', () => {
    expect(propostaPagatore(modalita(2, 1), [1, 2])).toBe(2);
  });

  it('intestatario unico che non è più membro: soldi comuni', () => {
    expect(propostaPagatore(modalita(null, 3), [1, 2])).toBe(SOLDI_COMUNI);
  });
});

describe('leggiQuota', () => {
  it('vuoto e zero valgono 0, gli importi si leggono all italiana', () => {
    expect(leggiQuota('')).toBe(0);
    expect(leggiQuota('0,00')).toBe(0);
    expect(leggiQuota('33,34')).toBe(33.34);
    expect(leggiQuota('abc')).toBeNull();
    expect(leggiQuota('1,234')).toBeNull();
  });
});

describe('dividiResto', () => {
  it('divide il resto tra chi non ha quota', () => {
    expect(dividiResto([50, 0], 3000)).toEqual([50, 30]);
  });

  it('i centesimi avanzati vanno ai primi', () => {
    expect(dividiResto([0, 0, 0], 10000)).toEqual([33.34, 33.33, 33.33]);
  });

  it('se tutti hanno una quota divide tra tutti', () => {
    expect(dividiResto([10, 10], 101)).toEqual([10.51, 10.5]);
  });

  it('con residuo nullo o negativo non cambia nulla', () => {
    expect(dividiResto([50, 40], -1000)).toEqual([50, 40]);
  });
});
