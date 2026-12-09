import type { Utenza } from '../../core/modelli';

import { contaCampiLetti, estraiDatiBolletta, leggiData, suggerisciUtenza } from './estrai-dati-bolletta';

// Testi di esempio anonimi, con fornitori e numeri inventati.
const LUCE =
  'EnergiaX S.p.A. Bolletta energia elettrica Fattura n. 2026/123456 Data emissione 10/01/2027 ' +
  'Periodo di fatturazione dal 01/11/2026 al 31/12/2026 Consumo fatturato 420 kWh ' +
  'Quota fissa € 12,40 Imposte € 9,80 Totale da pagare € 118,60 Scadenza 20/01/2027';

const GAS =
  'GasPiù Srl Fornitura gas naturale PDR 12345678901234 Numero fattura: GP-2027-00045 ' +
  'Emessa il 5 febbraio 2027 Periodo di competenza: dal 01/12/2026 al 31/01/2027 ' +
  'Consumi fatturati 135 Smc Importo da pagare 96,35 euro da pagare entro il 28/02/2027';

const ACQUA =
  'Acquedotto Rio Servizio idrico integrato Bolletta n° 778/2027 Data fattura 12/03/2027 ' +
  'Periodo di riferimento dal 01/01/2027 al 28/02/2027 Consumo 38 mc Totale bolletta € 1.234,56 Scadenza 15/04/2027';

const INTERNET =
  'FibraNet Offerta fibra Fattura n. FN-90817 del 01/02/2027 Data emissione 01/02/2027 ' +
  'Periodo 01/02/2027 - 28/02/2027 Traffico dati 120 GB Totale da pagare € 29,90 Pagamento entro il 10/02/2027';

describe('leggiData', () => {
  it.each([
    ['20/01/2027', '2027-01-20'],
    ['20-1-27', '2027-01-20'],
    ['20.01.2027', '2027-01-20'],
    ['20 gennaio 2027', '2027-01-20'],
    ['3 sett. 2026', '2026-09-03'],
    ['5 Feb 2027', '2027-02-05'],
  ])('interpreta "%s"', (testo, atteso) => {
    expect(leggiData(testo)).toBe(atteso);
  });

  it('rifiuta date inesistenti', () => {
    expect(leggiData('31/02/2027')).toBeNull();
    expect(leggiData('20/13/2027')).toBeNull();
    expect(leggiData('abc')).toBeNull();
  });
});

describe('estraiDatiBolletta: importi', () => {
  const importo = (testo: string) => estraiDatiBolletta(testo).importo?.valore ?? null;

  it('interpreta i formati italiani', () => {
    expect(importo('Totale da pagare 1.234,56 €')).toBe(1234.56);
    expect(importo('Totale da pagare € 12,5')).toBe(12.5);
    expect(importo('Totale da pagare € 1234')).toBe(1234);
    expect(importo('Totale da pagare EUR 45,30')).toBe(45.3);
  });

  it('senza etichetta non indovina un importo', () => {
    expect(importo('Quota fissa € 12,40 Imposte € 9,80')).toBeNull();
  });

  it('scarta un importo pari a zero', () => {
    expect(importo('Totale da pagare € 0,00')).toBeNull();
  });

  it('con più importi propone il totale da pagare e non una voce parziale', () => {
    const dati = estraiDatiBolletta(LUCE);
    expect(dati.importo).toEqual({ valore: 118.6, affidabilita: 'alta' });
  });

  it('conguaglio a credito: importo negativo', () => {
    expect(importo('Bolletta di conguaglio Importo a credito € 45,20 Rimborso accreditato')).toBe(-45.2);
    expect(importo('Credito a suo favore € 10,00')).toBe(-10);
  });

  it('corregge le confusioni OCR tra O e 0 accanto a cifre', () => {
    expect(estraiDatiBolletta('Scadenza 2O/O1/2O27').dataScadenza?.valore).toBe('2027-01-20');
  });
});

describe('estraiDatiBolletta: testi di esempio', () => {
  it('luce', () => {
    const dati = estraiDatiBolletta(LUCE);
    expect(dati.numeroDocumento?.valore).toBe('2026/123456');
    expect(dati.dataEmissione?.valore).toBe('2027-01-10');
    expect(dati.periodoDal?.valore).toBe('2026-11-01');
    expect(dati.periodoAl?.valore).toBe('2026-12-31');
    expect(dati.consumo).toEqual({ valore: 420, affidabilita: 'alta' });
    expect(dati.importo?.valore).toBe(118.6);
    expect(dati.dataScadenza?.valore).toBe('2027-01-20');
    expect(contaCampiLetti(dati)).toBe(7);
  });

  it('gas', () => {
    const dati = estraiDatiBolletta(GAS);
    expect(dati.numeroDocumento?.valore).toBe('GP-2027-00045');
    expect(dati.dataEmissione?.valore).toBe('2027-02-05');
    expect(dati.periodoDal?.valore).toBe('2026-12-01');
    expect(dati.periodoAl?.valore).toBe('2027-01-31');
    expect(dati.consumo?.valore).toBe(135);
    expect(dati.importo?.valore).toBe(96.35);
    expect(dati.dataScadenza?.valore).toBe('2027-02-28');
  });

  it('acqua', () => {
    const dati = estraiDatiBolletta(ACQUA);
    expect(dati.numeroDocumento?.valore).toBe('778/2027');
    expect(dati.dataEmissione?.valore).toBe('2027-03-12');
    expect(dati.periodoDal?.valore).toBe('2027-01-01');
    expect(dati.periodoAl?.valore).toBe('2027-02-28');
    expect(dati.consumo?.valore).toBe(38);
    expect(dati.importo?.valore).toBe(1234.56);
    expect(dati.dataScadenza?.valore).toBe('2027-04-15');
  });

  it('internet: consumo senza etichetta accettato con affidabilità media', () => {
    const dati = estraiDatiBolletta(INTERNET);
    expect(dati.numeroDocumento?.valore).toBe('FN-90817');
    expect(dati.periodoDal?.valore).toBe('2027-02-01');
    expect(dati.periodoAl?.valore).toBe('2027-02-28');
    expect(dati.consumo).toEqual({ valore: 120, affidabilita: 'media' });
    expect(dati.importo?.valore).toBe(29.9);
    expect(dati.dataScadenza?.valore).toBe('2027-02-10');
  });

  it('campo non riconosciuto: resta vuoto e gli altri non ne risentono', () => {
    const dati = estraiDatiBolletta('Totale da pagare € 50,00 Scadenza 20/01/2027');
    expect(dati.consumo).toBeNull();
    expect(dati.periodoDal).toBeNull();
    expect(dati.importo?.valore).toBe(50);
    expect(dati.dataScadenza?.valore).toBe('2027-01-20');
  });

  it('testo senza dati utili: nessun campo', () => {
    expect(contaCampiLetti(estraiDatiBolletta('Gentile cliente, grazie per averci scelto.'))).toBe(0);
  });
});

describe('estraiDatiBolletta: valori incoerenti', () => {
  it('scarta la scadenza anteriore all’emissione di oltre un anno', () => {
    const dati = estraiDatiBolletta('Data emissione 10/01/2027 Scadenza 20/01/2025');
    expect(dati.dataEmissione?.valore).toBe('2027-01-10');
    expect(dati.dataScadenza).toBeNull();
  });

  it('scarta un periodo invertito', () => {
    const dati = estraiDatiBolletta('Periodo dal 31/12/2026 al 01/11/2026');
    expect(dati.periodoDal).toBeNull();
    expect(dati.periodoAl).toBeNull();
  });
});

describe('suggerisciUtenza', () => {
  const utenza = (id: number, tipo: Utenza['tipo'], fornitoreNome: string | null, attiva = true): Utenza => ({
    id,
    nome: `Utenza ${id}`,
    tipo,
    fornitoreId: fornitoreNome ? id : null,
    fornitoreNome,
    codiceFornitura: null,
    unitaMisura: 'Nessuna',
    modalitaPagamentoId: null,
    modalitaPagamentoNome: null,
    attiva,
    pagamentoAutomatico: false,
  });

  it('corrispondenza univoca per fornitore', () => {
    const utenze = [utenza(1, 'Luce', 'EnergiaX'), utenza(2, 'Gas', 'GasPiù')];
    expect(suggerisciUtenza(LUCE, utenze)?.id).toBe(1);
    expect(suggerisciUtenza(GAS, utenze)?.id).toBe(2);
  });

  it('corrispondenza univoca per tipo, senza fornitore noto', () => {
    const utenze = [utenza(1, 'Luce', null), utenza(2, 'Gas', null)];
    expect(suggerisciUtenza('Consumo 420 kWh Totale da pagare € 10,00', utenze)?.id).toBe(1);
  });

  it('corrispondenza ambigua: nessuna selezione', () => {
    const utenze = [utenza(1, 'Luce', 'EnergiaX'), utenza(2, 'Luce', 'EnergiaX')];
    expect(suggerisciUtenza(LUCE, utenze)).toBeNull();
    expect(suggerisciUtenza('Consumo 420 kWh', [utenza(1, 'Luce', null), utenza(2, 'Luce', null)])).toBeNull();
  });

  it('fornitore uguale ma tipo diverso: sceglie in base al tipo', () => {
    const utenze = [utenza(1, 'Luce', 'EnergiaX'), utenza(2, 'Gas', 'EnergiaX')];
    expect(suggerisciUtenza(LUCE, utenze)?.id).toBe(1);
  });

  it('corrispondenza assente: nessuna selezione', () => {
    expect(suggerisciUtenza(LUCE, [utenza(1, 'Internet', 'FibraNet')])).toBeNull();
    expect(suggerisciUtenza('Testo generico', [utenza(1, 'Luce', 'EnergiaX')])).toBeNull();
  });

  it('ignora le utenze disattivate', () => {
    expect(suggerisciUtenza(LUCE, [utenza(1, 'Luce', 'EnergiaX', false)])).toBeNull();
  });
});
