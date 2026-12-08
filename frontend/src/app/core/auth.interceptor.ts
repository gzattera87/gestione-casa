import { HttpErrorResponse, type HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { FirebaseError } from 'firebase/app';
import { from, switchMap } from 'rxjs';

import { environment } from '../../environments/environment';

import { AuthService } from './auth.service';

/**
 * Aggiunge il Bearer token Firebase alle sole chiamate verso le nostre API. Se il token
 * scaduto non si può rinnovare per mancanza di rete, la chiamata fallisce come errore di
 * rete (status 0): per l'app è "offline", non un problema di sessione.
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith(environment.apiUrl)) {
    return next(req);
  }

  const auth = inject(AuthService);
  const token = auth.idToken().catch((errore: unknown) => {
    if (errore instanceof FirebaseError && errore.code === 'auth/network-request-failed') {
      throw new HttpErrorResponse({ status: 0, statusText: 'Offline', url: req.url, error: errore });
    }
    throw errore;
  });
  return from(token).pipe(
    switchMap((token) => next(token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req)),
  );
};
