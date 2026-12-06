import { Component, type OnInit, inject, signal } from '@angular/core';
import { IonIcon, IonLabel, IonTabBar, IonTabButton, IonTabs, IonToast } from '@ionic/angular';
import { addIcons } from 'ionicons';
import { pieChart, receipt, settings, swapVertical } from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';

@Component({
  selector: 'app-tabs',
  templateUrl: 'tabs.page.html',
  styleUrls: ['tabs.page.scss'],
  imports: [IonTabs, IonTabBar, IonTabButton, IonIcon, IonLabel, IonToast],
})
export class TabsPage implements OnInit {
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);

  readonly errore = signal<string | null>(null);

  constructor() {
    addIcons({ swapVertical, receipt, pieChart, settings });
  }

  ngOnInit(): void {
    void this.carica();
  }

  readonly riprova = (): void => {
    void this.carica();
  };

  private async carica(): Promise<void> {
    try {
      await this.abitazioneCorrente.inizializza();
    } catch {
      this.errore.set('Impossibile caricare le abitazioni. Controlla la connessione.');
    }
  }
}
