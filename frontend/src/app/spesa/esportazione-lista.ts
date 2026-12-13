import type { ArticoloSpesa, ListaSpesa } from '../core/modelli';

/** Gli articoli che finiscono nel PDF e nel messaggio, nell'ordine della lista. */
export function righeDaAcquistare(lista: ListaSpesa): ArticoloSpesa[] {
  return lista.articoli.filter((a) => !a.acquistato);
}

/** "Latte — 2 l (scremato)": quantità e nota solo se ci sono. */
export function descriviArticolo(articolo: ArticoloSpesa): string {
  const quantita = articolo.quantita ? ` — ${articolo.quantita}` : '';
  const nota = articolo.nota ? ` (${articolo.nota})` : '';
  return `${articolo.nome}${quantita}${nota}`;
}

export function testoWhatsApp(lista: ListaSpesa): string {
  const righe = righeDaAcquistare(lista).map((a) => `☐ ${descriviArticolo(a)}`);
  return [`🛒 ${lista.nome}`, '', ...righe].join('\n');
}

/** Apre WhatsApp (app o web) con il testo pronto; il destinatario si sceglie lì. */
export function linkWhatsApp(testo: string): string {
  return `https://wa.me/?text=${encodeURIComponent(testo)}`;
}
