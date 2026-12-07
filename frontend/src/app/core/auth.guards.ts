import { inject } from '@angular/core';
import { type CanActivateFn, Router } from '@angular/router';

import { AuthService } from './auth.service';
import { SbloccoBiometricoService } from './sblocco-biometrico.service';

// inject() funziona solo in modo sincrono: dopo un await il contesto di injection
// non c'è più (errore NG0203). Le dipendenze vanno quindi prese prima di attendere.

/**
 * Rotte protette: senza sessione si va al login. Con lo sblocco biometrico attivo
 * si attende lo sblocco, così nessuna pagina chiama le API prima della verifica.
 */
export const authGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const sblocco = inject(SbloccoBiometricoService);
  const router = inject(Router);
  await auth.pronto;
  if (!auth.autenticato()) {
    return router.createUrlTree(['/login']);
  }
  return (await sblocco.attendiSblocco()) ? true : router.createUrlTree(['/login']);
};

/** Pagina di login: chi è già autenticato va direttamente all'app. */
export const loginGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  await auth.pronto;
  return auth.autenticato() ? router.createUrlTree(['/tabs']) : true;
};
