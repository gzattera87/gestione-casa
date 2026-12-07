import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, input, type OnInit, signal } from '@angular/core';
import { Router } from '@angular/router';
import { IonButton, IonContent, IonIcon, IonSpinner, IonText } from '@ionic/angular';
import { addIcons } from 'ionicons';
import { alertCircle, home, mailOpen } from 'ionicons/icons';

import { AbitazioniService } from '../abitazioni/abitazioni.service';
import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { AuthService } from '../core/auth.service';
import { messaggioErrore } from '../core/errori';
import { salvaInvitoInSospeso } from '../core/invito-in-sospeso';
import type { AnteprimaInvito } from '../core/modelli';
import { SbloccoBiometricoService } from '../core/sblocco-biometrico.service';

type Stato = 'caricamento' | 'anteprima' | 'non-valido' | 'errore';

/**
 * Link d'invito /invito/:codice, aperto anche senza sessione: in quel caso si salva il
 * codice e si passa dal login, che riporta qui. Poi anteprima e Accetta/Rifiuta.
 */
@Component({
  selector: 'app-invito',
  templateUrl: 'invito.page.html',
  styleUrls: ['invito.page.scss'],
  imports: [IonContent, IonButton, IonIcon, IonText, IonSpinner],
})
export class InvitoPage implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly sblocco = inject(SbloccoBiometricoService);
  private readonly servizio = inject(AbitazioniService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly router = inject(Router);

  /** Dalla rotta /invito/:codice. */
  readonly codice = input.required<string>();

  readonly stato = signal<Stato>('caricamento');
  readonly anteprima = signal<AnteprimaInvito | null>(null);
  readonly errore = signal<string | null>(null);
  readonly inCorso = signal(false);

  constructor() {
    addIcons({ home, mailOpen, alertCircle });
  }

  async ngOnInit(): Promise<void> {
    await this.auth.pronto;
    if (!this.auth.autenticato()) {
      await salvaInvitoInSospeso(this.codice());
      await this.router.navigateByUrl('/login', { replaceUrl: true });
      return;
    }
    // Con lo sblocco biometrico attivo, nessuna API prima della verifica.
    if (!(await this.sblocco.attendiSblocco())) {
      return;
    }
    await this.carica();
  }

  async carica(): Promise<void> {
    this.stato.set('caricamento');
    try {
      this.anteprima.set(await this.servizio.anteprimaInvito(this.codice()));
      this.stato.set('anteprima');
    } catch (errore) {
      this.gestisciErrore(errore);
    }
  }

  async accetta(): Promise<void> {
    this.inCorso.set(true);
    try {
      const { abitazioneId } = await this.servizio.accettaInvito(this.codice());
      await this.abitazioneCorrente.aggiorna();
      await this.abitazioneCorrente.seleziona(abitazioneId);
      await this.router.navigateByUrl('/tabs/movimenti', { replaceUrl: true });
    } catch (errore) {
      this.gestisciErrore(errore);
    } finally {
      this.inCorso.set(false);
    }
  }

  async apri(): Promise<void> {
    const anteprima = this.anteprima();
    await this.abitazioneCorrente.inizializza();
    if (anteprima) {
      await this.abitazioneCorrente.seleziona(anteprima.abitazioneId);
    }
    await this.router.navigateByUrl('/tabs/movimenti', { replaceUrl: true });
  }

  async rifiuta(): Promise<void> {
    await this.router.navigateByUrl('/tabs', { replaceUrl: true });
  }

  private gestisciErrore(errore: unknown): void {
    if (errore instanceof HttpErrorResponse && errore.status === 410) {
      this.stato.set('non-valido');
    } else {
      this.errore.set(messaggioErrore(errore));
      this.stato.set('errore');
    }
  }
}
