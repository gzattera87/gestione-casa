/**
 * Attesa della lettura delle anagrafiche di una pagina: in sospeso finché non ne parte una, anche se
 * l'abitazione corrente non è ancora nota. A ogni nuova lettura (cambio di abitazione) si attende quella.
 */
export class PrimaLettura {
  private risolvi: (() => void) | null = null;
  private corrente = new Promise<void>((fine) => (this.risolvi = fine));

  avvia(lettura: Promise<void>): void {
    if (this.risolvi) {
      // Chi aspettava da prima della prima lettura riceve la promessa iniziale.
      void lettura.then(this.risolvi);
      this.risolvi = null;
    }
    this.corrente = lettura;
  }

  pronta(): Promise<void> {
    return this.corrente;
  }
}
