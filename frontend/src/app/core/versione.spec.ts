import { stessaVersioneSemantica, versioneApp } from './versione';

describe('versione', () => {
  it('la versione dell app è semantica con metadati di build', () => {
    expect(versioneApp).toMatch(/^\d+\.\d+\.\d+\+[0-9A-Za-z.-]+$/);
  });

  it('stessa versione', () => {
    expect(stessaVersioneSemantica('1.2.0+45.abc1234', '1.2.0+45.abc1234')).toBe(true);
  });

  it('metadati diversi, stessa versione', () => {
    expect(stessaVersioneSemantica('1.2.0+45.abc1234', '1.2.0+44.def5678')).toBe(true);
    expect(stessaVersioneSemantica('1.2.0+dev', '1.2.0')).toBe(true);
  });

  it('versioni diverse', () => {
    expect(stessaVersioneSemantica('1.1.0+40.aaa1111', '1.2.0+45.abc1234')).toBe(false);
    expect(stessaVersioneSemantica('1.2.0+dev', '1.2.1+dev')).toBe(false);
  });
});
