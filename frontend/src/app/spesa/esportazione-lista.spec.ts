import type { ArticoloSpesa, ListaSpesa } from '../core/modelli';

import { linkWhatsApp, righeDaAcquistare, testoWhatsApp } from './esportazione-lista';

const articolo = (nome: string, altro: Partial<ArticoloSpesa> = {}): ArticoloSpesa => ({
  id: 1,
  nome,
  quantita: null,
  nota: null,
  acquistato: false,
  acquistatoIl: null,
  acquistatoDaNome: null,
  creatoDaNome: 'Mario',
  ...altro,
});

const LISTA: ListaSpesa = {
  id: 1,
  nome: 'Supermercato',
  articoli: [
    articolo('Latte', { quantita: '2 l', nota: 'scremato' }),
    articolo('Uova'),
    articolo('Pane', { acquistato: true }),
  ],
};

describe('esportazione della lista', () => {
  it('tiene solo gli articoli da acquistare', () => {
    expect(righeDaAcquistare(LISTA).map((a) => a.nome)).toEqual(['Latte', 'Uova']);
  });

  it('compone il messaggio per WhatsApp', () => {
    expect(testoWhatsApp(LISTA)).toBe('🛒 Supermercato\n\n☐ Latte — 2 l (scremato)\n☐ Uova');
  });

  it('omette le parti mancanti', () => {
    const lista = {
      ...LISTA,
      articoli: [articolo('Burro', { quantita: 'x3' }), articolo('Sale', { nota: 'fino' })],
    };

    expect(testoWhatsApp(lista)).toBe('🛒 Supermercato\n\n☐ Burro — x3\n☐ Sale (fino)');
  });

  it('codifica il testo nel link', () => {
    expect(linkWhatsApp('🛒 Casa & orto\n☐ Uova?')).toBe(
      'https://wa.me/?text=%F0%9F%9B%92%20Casa%20%26%20orto%0A%E2%98%90%20Uova%3F',
    );
  });
});
