import { inject } from '@angular/core';
import { type CanActivateFn, Router } from '@angular/router';

import { AuthService } from './auth.service';

/** Rotte protette: senza sessione si va al login. */
export const authGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  await auth.pronto;
  return auth.autenticato() ? true : inject(Router).createUrlTree(['/login']);
};

/** Pagina di login: chi è già autenticato va direttamente all'app. */
export const loginGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  await auth.pronto;
  return auth.autenticato() ? inject(Router).createUrlTree(['/tabs']) : true;
};
