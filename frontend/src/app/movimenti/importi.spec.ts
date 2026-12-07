import { leggiConsumo, leggiImporto, leggiImportoConSegno, oggiIso, scriviImporto } from './importi';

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

describe('leggiImportoConSegno e leggiConsumo', () => {
  it.each([
    ['118,60', 118.6],
    ['-35,20', -35.2],
    ['−1.250,5', -1250.5],
  ])('importo "%s" → %d', (testo, atteso) => {
    expect(leggiImportoConSegno(testo)).toBe(atteso);
  });

  it.each(['', '0', '-0', '-', '10,123', '--5'])('"%s" non è un importo con segno valido', (testo) => {
    expect(leggiImportoConSegno(testo)).toBeNull();
  });

  it.each([
    ['420', 420],
    ['0', 0],
    ['12,345', 12.345],
    ['1.250,5', 1250.5],
  ])('consumo "%s" → %d', (testo, atteso) => {
    expect(leggiConsumo(testo)).toBe(atteso);
  });

  it.each(['', '-1', '1,2345', 'abc'])('"%s" non è un consumo valido', (testo) => {
    expect(leggiConsumo(testo)).toBeNull();
  });
});
