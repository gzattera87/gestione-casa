import { contieneTesto } from './testo';

describe('contieneTesto', () => {
  it('ignora maiuscole, accenti e spazi esterni', () => {
    expect(contieneTesto('Caffè e bar', 'caffe')).toBe(true);
    expect(contieneTesto('Caffè e bar', ' CAFFE ')).toBe(true);
    expect(contieneTesto('Caffe', 'caffè')).toBe(true);
  });

  it('trova una parte del nome', () => {
    expect(contieneTesto('Esselunga', 'sel')).toBe(true);
    expect(contieneTesto('Enel', 'sel')).toBe(false);
  });

  it('con il testo vuoto trova tutto', () => {
    expect(contieneTesto('Enel', '')).toBe(true);
    expect(contieneTesto('Enel', '   ')).toBe(true);
  });
});
