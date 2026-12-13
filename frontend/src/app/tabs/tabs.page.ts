import { Component, type OnInit, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { IonIcon, IonLabel, IonTabBar, IonTabButton, IonTabs, IonToast } from '@ionic/angular';
import { addIcons } from 'ionicons';
import { cart, pieChart, receipt, settings, swapHorizontal, swapVertical } from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { NotificheService } from '../core/notifiche.service';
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
  private readonly notifiche = inject(NotificheService);

  readonly errore = signal<string | null>(null);

  constructor() {
    addIcons({ swapVertical, receipt, cart, swapHorizontal, pieChart, settings });
  }

  ngOnInit(): void {
    void this.carica();
    // Le rotte /tabs si aprono dopo login e sblocco: si inviano i movimenti rimasti in coda.
    void this.sincronizzazione.avvia();
    // Notifiche: stato del dispositivo, rinnovo del token FCM, messaggi in primo piano.
    void this.notifiche.inizializza();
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
