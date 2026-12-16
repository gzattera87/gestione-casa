import type { Routes } from '@angular/router';

import { abitazioneDaNotificaGuard } from '../core/abitazione-da-notifica.guard';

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
        path: 'movimenti/importazione',
        loadComponent: () => import('../movimenti/importazione/importazione.page').then((m) => m.ImportazionePage),
      },
      {
        path: 'bollette',
        loadComponent: () => import('../bollette/bollette.page').then((m) => m.BollettePage),
        // Dalle notifiche: ?abitazione=ID. "always" perché arrivano anche con la scheda già aperta
        // (cambia solo la query, che di norma non riesegue le guard).
        canActivate: [abitazioneDaNotificaGuard],
        runGuardsAndResolvers: 'always',
      },
      {
        path: 'spesa',
        loadComponent: () => import('../spesa/liste-spesa.page').then((m) => m.ListeSpesaPage),
      },
      {
        path: 'spesa/:id',
        loadComponent: () => import('../spesa/lista-spesa.page').then((m) => m.ListaSpesaPage),
      },
      {
        path: 'dare-avere',
        loadComponent: () => import('../dare-avere/dare-avere.page').then((m) => m.DareAverePage),
      },
      {
        path: 'dashboard',
        loadComponent: () => import('../dashboard/dashboard.page').then((m) => m.DashboardPage),
      },
      {
        path: 'dashboard/conti',
        loadComponent: () => import('../ripartizione/conti.page').then((m) => m.ContiPage),
      },
      {
        path: 'impostazioni',
        loadComponent: () => import('../impostazioni/impostazioni.page').then((m) => m.ImpostazioniPage),
      },
      {
        path: 'impostazioni/abitazioni',
        loadComponent: () => import('../abitazioni/abitazioni.page').then((m) => m.AbitazioniPage),
      },
      {
        path: 'impostazioni/abitazioni/:id',
        loadComponent: () => import('../abitazioni/abitazione.page').then((m) => m.AbitazionePage),
      },
      {
        path: 'impostazioni/abitazioni/:id/membri',
        loadComponent: () => import('../abitazioni/membri.page').then((m) => m.MembriPage),
      },
      {
        path: 'impostazioni/abitazioni/:id/ripartizione',
        loadComponent: () =>
          import('../ripartizione/impostazioni-ripartizione.page').then((m) => m.ImpostazioniRipartizionePage),
      },
      {
        path: 'impostazioni/abitazioni/:id/dare-avere',
        loadComponent: () =>
          import('../dare-avere/impostazioni-dare-avere.page').then((m) => m.ImpostazioniDareAverePage),
      },
      {
        path: 'impostazioni/categorie',
        loadComponent: () => import('../anagrafiche/categorie.page').then((m) => m.CategoriePage),
      },
      {
        path: 'impostazioni/conti',
        loadComponent: () => import('../anagrafiche/conti-anagrafica.page').then((m) => m.ContiAnagraficaPage),
      },
      {
        path: 'impostazioni/modalita-pagamento',
        loadComponent: () => import('../anagrafiche/modalita-pagamento.page').then((m) => m.ModalitaPagamentoPage),
      },
      {
        path: 'impostazioni/fornitori',
        loadComponent: () => import('../anagrafiche/fornitori.page').then((m) => m.FornitoriPage),
      },
      {
        path: 'impostazioni/categorie-utenza',
        loadComponent: () => import('../anagrafiche/categorie-utenza.page').then((m) => m.CategorieUtenzaPage),
      },
      {
        path: 'impostazioni/utenze',
        loadComponent: () => import('../anagrafiche/utenze.page').then((m) => m.UtenzePage),
      },
      {
        path: 'impostazioni/ricorrenze',
        loadComponent: () => import('../anagrafiche/ricorrenze.page').then((m) => m.RicorrenzePage),
      },
      {
        path: '',
        redirectTo: '/tabs/movimenti',
        pathMatch: 'full',
      },
    ],
  },
];
