import { dataBreve, occorrenza, primeDate, testoRipetizione } from './calendario-ricorrenza';

/** Stessi casi di CalendarioRicorrenzaTests nel backend. */
describe('calendario-ricorrenza', () => {
  const date = (
    inizio: string,
    frequenza: 'Settimanale' | 'Mensile' | 'Annuale',
    intervallo: number,
    ...indici: number[]
  ) => indici.map((n) => occorrenza(inizio, frequenza, intervallo, n));

  it('fine mese: cade l’ultimo giorno e torna al 31', () => {
    expect(date('2027-01-31', 'Mensile', 1, 0, 1, 2, 3)).toEqual([
      '2027-01-31',
      '2027-02-28',
      '2027-03-31',
      '2027-04-30',
    ]);
  });

  it('ogni tre mesi', () => {
    expect(date('2027-01-10', 'Mensile', 3, 0, 1, 2)).toEqual(['2027-01-10', '2027-04-10', '2027-07-10']);
  });

  it('annuale dal 29 febbraio', () => {
    expect(date('2028-02-29', 'Annuale', 1, 1, 4)).toEqual(['2029-02-28', '2032-02-29']);
  });

  it('settimanale ogni due settimane', () => {
    expect(date('2027-01-04', 'Settimanale', 2, 0, 1, 2)).toEqual(['2027-01-04', '2027-01-18', '2027-02-01']);
  });

  it('a cavallo dell’anno', () => {
    expect(date('2027-11-30', 'Mensile', 1, 3)).toEqual(['2028-02-29']);
    expect(date('2027-12-27', 'Settimanale', 1, 1)).toEqual(['2028-01-03']);
  });

  it('prime date nei limiti di fine e numero di occorrenze', () => {
    expect(primeDate({ frequenza: 'Mensile', intervallo: 1, dataInizio: '2027-01-31' })).toEqual([
      '2027-01-31',
      '2027-02-28',
      '2027-03-31',
    ]);
    expect(primeDate({ frequenza: 'Mensile', intervallo: 1, dataInizio: '2027-01-05', numeroOccorrenze: 2 })).toEqual([
      '2027-01-05',
      '2027-02-05',
    ]);
    expect(
      primeDate({ frequenza: 'Mensile', intervallo: 1, dataInizio: '2027-01-05', dataFine: '2027-01-31' }),
    ).toEqual(['2027-01-05']);
  });

  it('descrive la ripetizione in linguaggio naturale', () => {
    expect(testoRipetizione({ frequenza: 'Mensile', intervallo: 1, dataInizio: '2027-01-05' })).toBe('ogni mese il 5');
    expect(testoRipetizione({ frequenza: 'Mensile', intervallo: 3, dataInizio: '2027-01-10' })).toBe('ogni 3 mesi');
    expect(testoRipetizione({ frequenza: 'Annuale', intervallo: 1, dataInizio: '2027-03-15' })).toBe(
      'ogni anno il 15/03',
    );
    expect(testoRipetizione({ frequenza: 'Settimanale', intervallo: 2, dataInizio: '2027-01-04' })).toBe(
      'ogni 2 settimane',
    );
    expect(testoRipetizione({ frequenza: 'Settimanale', intervallo: 1, dataInizio: '2027-01-04' })).toBe(
      'ogni settimana',
    );
  });

  it('formatta le date all’italiana', () => {
    expect(dataBreve('2027-03-05')).toBe('05/03/2027');
  });
});
