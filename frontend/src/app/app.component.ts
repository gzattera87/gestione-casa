import { Component, inject } from '@angular/core';
import { IonApp, IonRouterOutlet } from '@ionic/angular';

import { AmbienteService } from './core/ambiente.service';

@Component({
  selector: 'app-root',
  templateUrl: 'app.component.html',
  styleUrls: ['app.component.scss'],
  imports: [IonApp, IonRouterOutlet],
})
export class AppComponent {
  readonly etichettaAmbiente = inject(AmbienteService).etichetta;

  constructor() {
    void inject(AmbienteService).carica();
  }
}
