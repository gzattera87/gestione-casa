/** Forma di confronto di un testo: senza spazi esterni, accenti e maiuscole. */
function normalizza(testo: string): string {
  return testo
    .trim()
    .normalize('NFD')
    .replace(/\p{Diacritic}/gu, '')
    .toLowerCase();
}

/** Vero se `testo` contiene `cercato`, senza distinguere maiuscole e accenti. Un `cercato` vuoto trova tutto. */
export function contieneTesto(testo: string, cercato: string): boolean {
  return normalizza(testo).includes(normalizza(cercato));
}
