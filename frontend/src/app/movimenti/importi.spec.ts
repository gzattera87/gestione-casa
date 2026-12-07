import { leggiImporto, oggiIso, scriviImporto } from './importi';

describe('leggiImporto', () => {
  it.each([
    ['45,30', 45.3],
    ['45,3', 45.3],
    ['1.250,50', 1250.5],
    ['1250', 1250],
    ['1.250', 1250],
    ['45.30', 45.3],
    ['€ 12,5', 12.5],
  ])('"%s" → %d', (testo, atteso) => {
    expect(leggiImporto(testo)).toBe(atteso);
  });

  it.each(['', '0', '0,00', '-5', '10,123', 'abc', '1,2,3'])('"%s" non è un importo valido', (testo) => {
    expect(leggiImporto(testo)).toBeNull();
  });
});

describe('scriviImporto e oggiIso', () => {
  it('formatta con la virgola e due decimali', () => {
    expect(scriviImporto(1250.5)).toBe('1250,50');
  });

  it('usa la data locale', () => {
    expect(oggiIso(new Date(2027, 0, 5, 23, 30))).toBe('2027-01-05');
  });
});
