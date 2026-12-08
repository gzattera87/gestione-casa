import { HttpErrorResponse } from '@angular/common/http';

interface ProblemDetails {
  title?: string;
  detail?: string;
  errors?: Record<string, string[]>;
}

/** Nomi (Error.name) degli errori locali con un messaggio già leggibile. */
const MESSAGGI_LOCALI = new Set(['DatiNonDisponibiliOffline', 'CodaNonDisponibile', 'ServeConnessione']);

/** "Serve la connessione": azione che richiede il server, tentata offline. */
export class ServeConnessione extends Error {
  constructor() {
    super('Serve la connessione');
    this.name = 'ServeConnessione';
  }
}

/** Messaggio leggibile da un errore HTTP dell'API (ProblemDetails RFC 9457). */
export function messaggioErrore(errore: unknown): string {
  if (errore instanceof HttpErrorResponse) {
    if (errore.status === 0) {
      return 'Impossibile contattare il server. Controlla la connessione.';
    }
    const problema = errore.error as ProblemDetails | null;
    const primoErrore = problema?.errors ? Object.values(problema.errors).flat()[0] : undefined;
    return primoErrore ?? problema?.detail ?? problema?.title ?? `Errore ${errore.status}`;
  }
  // Errori dell'app pensati per l'utente (es. "Dati non disponibili offline", "Serve la connessione").
  if (errore instanceof Error && MESSAGGI_LOCALI.has(errore.name)) {
    return errore.message;
  }
  return 'Si è verificato un errore imprevisto.';
}
