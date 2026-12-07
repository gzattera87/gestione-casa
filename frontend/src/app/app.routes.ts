import type { Routes } from '@angular/router';

import { authGuard, loginGuard } from './core/auth.guards';

export const routes: Routes = [
  {
    path: 'login',
    canActivate: [loginGuard],
    loadComponent: () => import('./login/login.page').then((m) => m.LoginPage),
  },
  {
    // Link d'invito condiviso: aperto anche senza sessione, la pagina passa dal login.
    path: 'invito/:codice',
    loadComponent: () => import('./invito/invito.page').then((m) => m.InvitoPage),
  },
  {
    path: 'tabs',
    canActivate: [authGuard],
    loadChildren: () => import('./tabs/tabs.routes').then((m) => m.routes),
  },
  {
    path: '',
    redirectTo: '/tabs/movimenti',
    pathMatch: 'full',
  },
  {
    path: '**',
    redirectTo: '/tabs/movimenti',
  },
];
