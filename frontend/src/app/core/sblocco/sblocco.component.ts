import { Component, effect, inject, signal, untracked } from '@angular/core';
import { Router } from '@angular/router';
import { IonButton, IonIcon, IonSpinner, IonText } from '@ionic/angular';
import { addIcons } from 'ionicons';
import { fingerPrint, lockClosed } from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../abitazione-corrente.service';
import { SbloccoBiometricoService } from '../sblocco-biometrico.service';

/**
 * Schermata a tutto schermo mostrata quando l'app è bloccata. Chiede subito la
 * biometria; se non riesce (o il browser vuole un gesto) offre Sblocca/Riprova.
 */
@Component({
  selector: 'app-sblocco',
  templateUrl: 'sblocco.component.html',
  styleUrls: ['sblocco.component.scss'],
  imports: [IonButton, IonIcon, IonSpinner, IonText],
})
export class SbloccoComponent {
  private readonly sblocco = inject(SbloccoBiometricoService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly router = inject(Router);

  readonly bloccato = this.sblocco.bloccato;
  readonly inCorso = signal(false);
  readonly fallito = signal(false);

  constructor() {
    addIcons({ fingerPrint, lockClosed });
    // Prompt automatico ogni volta che l'app si blocca.
    effect(() => {
      if (this.bloccato()) {
        untracked(() => {
          this.fallito.set(false);
          void this.sblocca();
        });
      }
    });
  }

  async sblocca(): Promise<void> {
    if (this.inCorso()) {
      return;
    }
    this.inCorso.set(true);
    try {
      this.fallito.set(!(await this.sblocco.sblocca()));
    } finally {
      this.inCorso.set(false);
    }
  }

  async esci(): Promise<void> {
    await this.sblocco.esci();
    await this.abitazioneCorrente.reimposta();
    await this.router.navigateByUrl('/login', { replaceUrl: true });
  }
}
