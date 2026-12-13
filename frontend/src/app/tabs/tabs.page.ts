import { Component, type OnInit, computed, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { IonIcon, IonLabel, IonTabBar, IonTabButton, IonTabs, IonToast, Platform } from '@ionic/angular';
import { addIcons } from 'ionicons';
import { cart, close, personCircle, swapHorizontal, swapVertical } from 'ionicons/icons';
import { filter, map } from 'rxjs';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { NotificheService } from '../core/notifiche.service';
import { SincronizzazioneService } from '../core/offline/sincronizzazione.service';

import { MiaAreaMenuComponent } from './mia-area-menu.component';

declare global {
  interface Window {
    /** Assente nei tipi DOM di TypeScript e in alcuni browser. */
    CloseWatcher?: new () => { onclose: (() => void) | null; destroy(): void };
  }
}

/** Le sezioni raccolte in "La mia area", sottopagine comprese. */
const SEZIONI_MIA_AREA = /^\/tabs\/(bollette|dashboard|impostazioni)(?=[/?#;]|$)/;

@Component({
  selector: 'app-tabs',
  templateUrl: 'tabs.page.html',
  styleUrls: ['tabs.page.scss'],
  imports: [IonTabs, IonTabBar, IonTabButton, IonIcon, IonLabel, IonToast, MiaAreaMenuComponent],
})
export class TabsPage implements OnInit {
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly router = inject(Router);
  private readonly sincronizzazione = inject(SincronizzazioneService);
  private readonly notifiche = inject(NotificheService);
  private readonly platform = inject(Platform);

  private readonly navigazioni = this.router.events.pipe(filter((e) => e instanceof NavigationEnd));
  private readonly url = toSignal(this.navigazioni.pipe(map((e) => e.urlAfterRedirects)), {
    initialValue: this.router.url,
  });

  readonly errore = signal<string | null>(null);
  readonly menuAperto = signal(false);
  readonly inMiaArea = computed(() => SEZIONI_MIA_AREA.test(this.url()));

  constructor() {
    addIcons({ swapVertical, cart, swapHorizontal, personCircle, close });

    // Un cambio di pagina per altri motivi (es. notifica) chiude il menu.
    this.navigazioni.pipe(takeUntilDestroyed()).subscribe(() => this.menuAperto.set(false));

    // Tasto Indietro, ascoltato solo a menu aperto.
    effect((onCleanup) => {
      if (!this.menuAperto()) {
        return;
      }
      const chiudi = () => this.menuAperto.set(false);
      // App nativa (Capacitor): priorità sopra gli overlay Ionic (100) e la navigazione (0).
      const indietro = this.platform.backButton.subscribeWithPriority(101, chiudi);
      // PWA: qui Ionic non emette backButton, il tasto Indietro di Android arriva da CloseWatcher.
      const guardiano = window.CloseWatcher ? new window.CloseWatcher() : null;
      if (guardiano) {
        guardiano.onclose = chiudi;
      }
      onCleanup(() => {
        indietro.unsubscribe();
        guardiano?.destroy();
      });
    });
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
