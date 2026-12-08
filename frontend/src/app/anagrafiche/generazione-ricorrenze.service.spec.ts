import { messaggioGenerazione } from './generazione-ricorrenze.service';

describe('messaggioGenerazione', () => {
  it('con soli movimenti resta il messaggio attuale', () => {
    expect(messaggioGenerazione({ movimentiCreati: 1, bolletteCreate: 0 })).toBe('Registrato 1 movimento ricorrente');
    expect(messaggioGenerazione({ movimentiCreati: 3, bolletteCreate: 0 })).toBe('Registrati 3 movimenti ricorrenti');
  });

  it('con bollette elenca movimenti e bollette, al singolare e al plurale', () => {
    expect(messaggioGenerazione({ movimentiCreati: 1, bolletteCreate: 1 })).toBe(
      'Registrati da ricorrenze: 1 movimento, 1 bolletta',
    );
    expect(messaggioGenerazione({ movimentiCreati: 2, bolletteCreate: 3 })).toBe(
      'Registrati da ricorrenze: 2 movimenti, 3 bollette',
    );
    expect(messaggioGenerazione({ movimentiCreati: 0, bolletteCreate: 2 })).toBe(
      'Registrati da ricorrenze: 2 bollette',
    );
  });

  it('senza nulla di registrato non dice niente', () => {
    expect(messaggioGenerazione({ movimentiCreati: 0, bolletteCreate: 0 })).toBeNull();
  });
});
