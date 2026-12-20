import { importoMovimento } from './stato';

describe('importoMovimento', () => {
  it.each([
    [300, 120, 180],
    [300, null, 300],
    [80, -30, 80],
    [-20, null, 20],
    [-20, -5, 20],
    // Dati storici con quota non più valida: importo pieno.
    [100, 100, 100],
    [100, 120, 100],
    [118.6, 18.6, 100],
  ])('bolletta %d con quota %s → movimento %d', (importo, quotaConguaglio, atteso) => {
    expect(importoMovimento({ importo, quotaConguaglio })).toBe(atteso);
  });

  it('senza quota indicata vale l’importo', () => {
    expect(importoMovimento({ importo: 240 })).toBe(240);
  });
});
