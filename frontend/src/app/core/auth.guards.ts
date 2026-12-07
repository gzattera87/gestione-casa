import { inject } from '@angular/core';
import { type CanActivateFn, Router } from '@angular/router';

import { AuthService } from './auth.service';

// inject() funziona solo in modo sincrono: dopo un await il contesto di injection
// non c'è più (errore NG0203). Le dipendenze vanno quindi prese prima di attendere.

/** Rotte protette: senza sessione si va al login. */
export const authGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  await auth.pronto;
  return auth.autenticato() ? true : router.createUrlTree(['/login']);
};

/** Pagina di login: chi è già autenticato va direttamente all'app. */
export const loginGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  await auth.pronto;
  return auth.autenticato() ? router.createUrlTree(['/tabs']) : true;
};
