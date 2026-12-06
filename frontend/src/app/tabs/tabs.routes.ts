import type { Routes } from '@angular/router';

import { TabsPage } from './tabs.page';

export const routes: Routes = [
  {
    path: '',
    component: TabsPage,
    children: [
      {
        path: 'movimenti',
        loadComponent: () => import('../movimenti/movimenti.page').then((m) => m.MovimentiPage),
      },
      {
        path: 'bollette',
        loadComponent: () => import('../bollette/bollette.page').then((m) => m.BollettePage),
      },
      {
        path: 'dashboard',
        loadComponent: () => import('../dashboard/dashboard.page').then((m) => m.DashboardPage),
      },
      {
        path: 'impostazioni',
        loadComponent: () => import('../impostazioni/impostazioni.page').then((m) => m.ImpostazioniPage),
      },
      {
        path: '',
        redirectTo: '/tabs/movimenti',
        pathMatch: 'full',
      },
    ],
  },
];
