/** Una serie di un grafico, in termini dell'app: nessun tipo di Chart.js esce da shared/grafici. */
export interface SerieGrafico {
  nome: string;
  /** Un valore per etichetta; null = dato mancante (le linee lo scavalcano). */
  valori: (number | null)[];
  /** Colore dell'entità (es. della categoria); senza, si usa la palette di riserva. */
  colore?: string;
}

/** Colori e preferenze dell'ambiente in cui si disegna. */
export interface TemaGrafico {
  scuro: boolean;
  testo: string;
  testoSecondario: string;
  griglia: string;
  superficie: string;
  /** prefers-reduced-motion: niente animazioni. */
  riduciMovimento: boolean;
}

/** Come si formattano i valori: euro con 2 decimali, oppure costo unitario a 4 decimali con unità. */
export interface FormatoValori {
  decimali: number;
  /** Suffisso dopo "€", es. "/kWh"; vuoto per gli importi. */
  suffisso?: string;
}
