import { Component, type OnInit, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { IonIcon, IonLabel, IonTabBar, IonTabButton, IonTabs, IonToast } from '@ionic/angular';
import { addIcons } from 'ionicons';
import { pieChart, receipt, settings, swapVertical } from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { SincronizzazioneService } from '../core/offline/sincronizzazione.service';

@Component({
  selector: 'app-tabs',
  templateUrl: 'tabs.page.html',
  styleUrls: ['tabs.page.scss'],
  imports: [IonTabs, IonTabBar, IonTabButton, IonIcon, IonLabel, IonToast],
})
export class TabsPage implements OnInit {
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly router = inject(Router);
  private readonly sincronizzazione = inject(SincronizzazioneService);

  readonly errore = signal<string | null>(null);

  constructor() {
    addIcons({ swapVertical, receipt, pieChart, settings });
  }

  ngOnInit(): void {
    void this.carica();
    // Le rotte /tabs si aprono dopo login e sblocco: si inviano i movimenti rimasti in coda.
    void this.sincronizzazione.avvia();
  }

  readonly riprova = (): void => {
    void this.carica();
  };

  private async carica(): Promise<void> {
    try {
      await this.abitazioneCorrente.inizializza();
      // Nessuna abitazione (es. ha eliminato o abbandonato l'ultima): si propone di crearne una.
      if (this.abitazioneCorrente.abitazioni().length === 0) {
        await this.router.navigateByUrl('/tabs/impostazioni/abitazioni');
      }
    } catch {
      this.errore.set('Impossibile caricare le abitazioni. Controlla la connessione.');
    }
  }
}
