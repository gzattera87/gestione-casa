import type { CategoriaRiepilogo, SerieCostoUnitario, SpeseAnno, UtenzeAnno } from '../core/modelli';

import {
  etichettaPeriodo,
  formattaVariazione,
  graficiCostoUnitario,
  meseMassimo,
  serieCategorie,
  serieUtenze,
  variazionePercentuale,
} from './calcoli';

function categoria(id: number, totale: number, colore: string | null = `#00000${id}`): CategoriaRiepilogo {
  return { id, nome: `C${id}`, colore, icona: null, attiva: true, totale };
}

function speseCon(categorie: CategoriaRiepilogo[]): SpeseAnno {
  return {
    anno: 2027,
    mesi: Array.from({ length: 12 }, (_, i) => ({
      mese: i + 1,
      totale: i === 0 ? categorie.reduce((s, c) => s + c.totale, 0) : 0,
      totaleAnnoPrecedente: 0,
      categorie: i === 0 ? categorie.map((c) => ({ categoriaId: c.id, importo: c.totale })) : [],
    })),
    totale: categorie.reduce((s, c) => s + c.totale, 0),
    totaleAnnoPrecedente: 0,
    categorie,
    membri: [],
  };
}

describe('variazione percentuale', () => {
  it('calcola +5,0% tra 12.600 e 12.000', () => {
    const v = variazionePercentuale(12600, 12000);
    expect(v).toBeCloseTo(5);
    expect(formattaVariazione(v!)).toBe('+5,0%');
  });

  it('è null se l anno precedente vale zero', () => {
    expect(variazionePercentuale(500, 0)).toBeNull();
  });

  it('formatta cali e invarianza', () => {
    expect(formattaVariazione(-12.34)).toBe('-12,3%');
    expect(formattaVariazione(0.01)).toBe('0,0%');
  });
});

describe('serieCategorie', () => {
  it('con al più 6 categorie fa una serie ciascuna, con il loro colore', () => {
    const serie = serieCategorie(speseCon([categoria(1, 300), categoria(2, 118.6)]));

    expect(serie.map((s) => s.nome)).toEqual(['C1', 'C2']);
    expect(serie[0]!.colore).toBe('#000001');
    expect(serie[0]!.valori).toHaveLength(12);
    expect(serie[0]!.valori[0]).toBe(300);
    expect(serie[1]!.valori[1]).toBe(0);
  });

  it('accorpa in "Altro" le categorie oltre la sesta', () => {
    const categorie = [1, 2, 3, 4, 5, 6, 7, 8].map((id) => categoria(id, 100 - id));
    const serie = serieCategorie(speseCon(categorie));

    expect(serie).toHaveLength(7);
    expect(serie.at(-1)!.nome).toBe('Altro');
    expect(serie.at(-1)!.valori[0]).toBe(93 + 92);
  });

  it('senza colore lascia scegliere la palette', () => {
    expect(serieCategorie(speseCon([categoria(1, 10, null)]))[0]!.colore).toBeUndefined();
  });
});

describe('serieUtenze', () => {
  it('colora per tipo e passa alla palette il secondo colore uguale', () => {
    const utenze: UtenzeAnno = {
      anno: 2027,
      mesi: Array.from({ length: 12 }, (_, i) => ({
        mese: i + 1,
        totale: 0,
        totaleAnnoPrecedente: 0,
        utenze: i === 4 ? [{ utenzaId: 2, importo: 25 }] : [],
      })),
      totale: 25,
      totaleAnnoPrecedente: 0,
      utenze: [
        { id: 1, nome: 'Luce casa', tipo: 'Luce', attiva: true, totale: 40 },
        { id: 3, nome: 'Luce box', tipo: 'Luce', attiva: true, totale: 10 },
        { id: 2, nome: 'Gas', tipo: 'Gas', attiva: true, totale: 25 },
      ],
    };

    const serie = serieUtenze(utenze);

    expect(serie[0]!.colore).toBe('#F9A825');
    expect(serie[1]!.colore).toBeUndefined();
    expect(serie[2]!.valori[4]).toBe(25);
  });
});

describe('graficiCostoUnitario', () => {
  const punto = (dal: string, al: string, costo: number) => ({
    bollettaId: 1,
    periodoDal: dal,
    periodoAl: al,
    consumo: 100,
    importo: costo * 100,
    costoUnitario: costo,
  });

  it('mette due utenze luce nello stesso grafico €/kWh e il gas in un altro', () => {
    const serie: SerieCostoUnitario[] = [
      {
        utenzaId: 1,
        nome: 'Luce casa',
        tipo: 'Luce',
        unitaMisura: 'kWh',
        punti: [punto('2026-11-01', '2026-12-31', 0.2824)],
      },
      {
        utenzaId: 2,
        nome: 'Luce box',
        tipo: 'Luce',
        unitaMisura: 'kWh',
        punti: [punto('2026-09-01', '2026-10-31', 0.3), punto('2026-11-01', '2026-12-31', 0.31)],
      },
      { utenzaId: 3, nome: 'Gas', tipo: 'Gas', unitaMisura: 'Smc', punti: [punto('2026-11-01', '2026-12-31', 1.2)] },
    ];

    const grafici = graficiCostoUnitario(serie);

    expect(grafici.map((g) => g.etichettaUnita)).toEqual(['€/kWh', '€/Smc']);
    const luce = grafici[0]!;
    expect(luce.etichette).toEqual(['set–ott 26', 'nov–dic 26']);
    expect(luce.serie.map((s) => s.nome)).toEqual(['Luce casa', 'Luce box']);
    expect(luce.serie[0]!.valori).toEqual([null, 0.2824]);
    expect(luce.serie[1]!.valori).toEqual([0.3, 0.31]);
    expect(luce.formato).toEqual({ decimali: 4, suffisso: '/kWh' });
  });
});

describe('etichettaPeriodo e meseMassimo', () => {
  it('scrive periodi di un mese, di più mesi e a cavallo d anno', () => {
    expect(etichettaPeriodo('2027-03-01', '2027-03-31')).toBe('mar 27');
    expect(etichettaPeriodo('2026-11-01', '2026-12-31')).toBe('nov–dic 26');
    expect(etichettaPeriodo('2026-12-15', '2027-02-15')).toBe('dic 26–feb 27');
  });

  it('trova il mese più alto, null se tutti zero', () => {
    expect(meseMassimo([0, 5, 9, 9, 1])).toBe(2);
    expect(meseMassimo([0, 0])).toBeNull();
  });
});
