import type { AvvisoSoglia } from '../core/modelli';

import { testoAvvisi, testoAvviso } from './avvisi-soglia';

const avviso = (modifiche: Partial<AvvisoSoglia> = {}): AvvisoSoglia => ({
  sogliaId: 1,
  categoriaId: 2,
  categoriaNome: 'Spesa alimentare',
  periodo: 'Mensile',
  inizioPeriodo: '2027-03-01',
  finePeriodo: '2027-03-31',
  importoSoglia: 300,
  percentualeAvviso: 80,
  speso: 250,
  percentualeRaggiunta: 83,
  superata: false,
  ...modifiche,
});

describe('testoAvviso', () => {
  it('descrive categoria, spesa, soglia, periodo e percentuale', () => {
    expect(testoAvviso(avviso())).toBe('Spesa alimentare: 250,00 € su 300,00 € questo mese (83%)');
  });

  it("per le soglie annuali dice quest'anno e indica il superamento", () => {
    const testo = testoAvviso(
      avviso({ periodo: 'Annuale', importoSoglia: 3000, speso: 3210.5, percentualeRaggiunta: 107, superata: true }),
    );

    expect(testo).toBe("Spesa alimentare: 3210,50 € su 3000,00 € quest'anno (107%, oltre la soglia)");
  });

  it('unisce più avvisi, null se non ce ne sono', () => {
    expect(testoAvvisi([])).toBeNull();
    expect(testoAvvisi(undefined)).toBeNull();
    expect(testoAvvisi([avviso(), avviso({ periodo: 'Annuale' })])?.split('\n')).toHaveLength(2);
  });
});
