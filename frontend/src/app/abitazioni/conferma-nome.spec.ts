import { nomeConfermato } from './conferma-nome';

describe('nomeConfermato', () => {
  it('accetta il nome esatto, ignorando spazi e maiuscole', () => {
    expect(nomeConfermato('Casa al mare', 'Casa al mare')).toBe(true);
    expect(nomeConfermato('  casa AL mare ', 'Casa al mare')).toBe(true);
  });

  it('rifiuta un nome diverso o vuoto', () => {
    expect(nomeConfermato('Casa', 'Casa al mare')).toBe(false);
    expect(nomeConfermato('', 'Casa al mare')).toBe(false);
    expect(nomeConfermato(undefined, 'Casa al mare')).toBe(false);
  });
});
