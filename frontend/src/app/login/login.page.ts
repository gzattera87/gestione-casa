import { Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { IonButton, IonContent, IonIcon, IonSpinner, IonText } from '@ionic/angular';
import { addIcons } from 'ionicons';
import { home, logoGoogle } from 'ionicons/icons';

import { AuthService } from '../core/auth.service';
import { prendiInvitoInSospeso } from '../core/invito-in-sospeso';

@Component({
  selector: 'app-login',
  templateUrl: 'login.page.html',
  styleUrls: ['login.page.scss'],
  imports: [IonContent, IonButton, IonIcon, IonText, IonSpinner],
})
export class LoginPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  readonly inCorso = signal(false);
  readonly errore = signal<string | null>(null);

  constructor() {
    addIcons({ home, logoGoogle });
  }

  async accedi(): Promise<void> {
    this.inCorso.set(true);
    this.errore.set(null);
    try {
      const esito = await this.auth.accediConGoogle();
      // Login annullato: si resta qui senza chiamare le API.
      if (esito === 'ok') {
        // Arrivati da un link d'invito: dopo il login si torna all'invito.
        const invito = await prendiInvitoInSospeso();
        await this.router.navigateByUrl(invito ? `/invito/${encodeURIComponent(invito)}` : '/tabs', {
          replaceUrl: true,
        });
      }
    } catch {
      this.errore.set('Accesso non riuscito. Riprova.');
    } finally {
      this.inCorso.set(false);
    }
  }
}
