import { HttpErrorResponse } from '@angular/common/http';

interface ProblemDetails {
  title?: string;
  detail?: string;
  errors?: Record<string, string[]>;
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
  return 'Si è verificato un errore imprevisto.';
}
