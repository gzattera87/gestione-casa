import { Component, inject } from '@angular/core';
import { IonApp, IonRouterOutlet } from '@ionic/angular';

import { AmbienteService } from './core/ambiente.service';
import { SbloccoComponent } from './core/sblocco/sblocco.component';
import { SbloccoBiometricoService } from './core/sblocco-biometrico.service';

@Component({
  selector: 'app-root',
  templateUrl: 'app.component.html',
  styleUrls: ['app.component.scss'],
  imports: [IonApp, IonRouterOutlet, SbloccoComponent],
})
export class AppComponent {
  readonly etichettaAmbiente = inject(AmbienteService).etichetta;
  /** Mentre l'app è bloccata le pagine sotto l'overlay non ricevono focus né input. */
  readonly bloccato = inject(SbloccoBiometricoService).bloccato;

  constructor() {
    void inject(AmbienteService).carica();
  }
}
