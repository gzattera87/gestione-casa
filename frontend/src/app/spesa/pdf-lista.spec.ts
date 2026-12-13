import type { ArticoloSpesa, ListaSpesa } from '../core/modelli';

import { creaDocumento, generaPdfLista, nomeFilePdf } from './pdf-lista';

const articolo = (id: number, nome: string, altro: Partial<ArticoloSpesa> = {}): ArticoloSpesa => ({
  id,
  nome,
  quantita: null,
  nota: null,
  acquistato: false,
  acquistatoIl: null,
  acquistatoDaNome: null,
  creatoDaNome: 'Mario',
  ...altro,
});

const lista = (articoli: ArticoloSpesa[], nome = 'Supermercato'): ListaSpesa => ({ id: 1, nome, articoli });

const OGGI = new Date(2026, 11, 13);

/** Le scritte del PDF (non compresso): operatori "(testo) Tj". */
const scritte = (documento: string): string[] => [...documento.matchAll(/\((.*)\) Tj/g)].map((m) => m[1]);

/** Le caselle disegnate: rettangoli "x y w h re". */
const caselle = (documento: string): number =>
  documento.match(/^-?[\d.]+ -?[\d.]+ -?[\d.]+ -?[\d.]+ re$/gm)?.length ?? 0;

describe('PDF della lista', () => {
  it('ha titolo, data e una riga con la casella per ogni articolo da acquistare', async () => {
    const doc = await creaDocumento(
      lista([articolo(1, 'Latte', { quantita: '2 l' }), articolo(2, 'Pane', { acquistato: true })]),
      OGGI,
    );
    const pdf = doc.output();

    // \x97 è il trattino lungo in Windows-1252, la codifica dei font standard.
    expect(scritte(pdf)).toEqual(['Supermercato', 'Stampata il 13/12/2026', 'Latte \x97 2 l']);
    expect(caselle(pdf)).toBe(1);
    expect(pdf).not.toContain('Pane');
  });

  it('con 80 articoli prosegue su più pagine senza perdere righe', async () => {
    const articoli = Array.from({ length: 80 }, (_, i) => articolo(i, `Articolo ${i + 1}`));

    const doc = await creaDocumento(lista(articoli), OGGI);

    expect(doc.getNumberOfPages()).toBeGreaterThan(1);
    expect(scritte(doc.output()).filter((s) => s.startsWith('Articolo '))).toHaveLength(80);
    expect(caselle(doc.output())).toBe(80);
  });

  it('spezza il testo lungo su più righe', async () => {
    const nota = 'parola '.repeat(28).trim();

    const doc = await creaDocumento(lista([articolo(1, 'Latte', { nota })]), OGGI);

    expect(scritte(doc.output()).length).toBeGreaterThan(3);
  });

  it('toglie le emoji, che i font del PDF non hanno', async () => {
    const doc = await creaDocumento(lista([articolo(1, 'Latte 🥛')], 'Spesa 🛒'), OGGI);

    expect(scritte(doc.output())).toEqual(['Spesa', 'Stampata il 13/12/2026', 'Latte']);
  });

  it('produce un file PDF con il nome della lista', async () => {
    const file = await generaPdfLista(lista([articolo(1, 'Latte')]), OGGI);

    expect(file.name).toBe('Lista spesa - Supermercato.pdf');
    expect(file.type).toBe('application/pdf');
    expect(file.size).toBeGreaterThan(0);
  });

  it('sostituisce i caratteri non validi nel nome del file', () => {
    expect(nomeFilePdf('Orto/Giardino: "nuovo"?')).toBe('Lista spesa - Orto-Giardino- -nuovo--.pdf');
  });
});
