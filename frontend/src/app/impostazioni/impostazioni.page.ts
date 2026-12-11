import { Component, Injector, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import {
  AlertController,
  IonButtons,
  IonContent,
  IonHeader,
  IonIcon,
  IonItem,
  IonLabel,
  IonList,
  IonListHeader,
  IonNote,
  IonSelect,
  IonSelectOption,
  IonSkeletonText,
  IonTitle,
  IonToggle,
  IonToolbar,
  type SelectCustomEvent,
  type ToggleCustomEvent,
  ToastController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import {
  business,
  fingerPrint,
  flash,
  home,
  logOut,
  personCircle,
  pricetags,
  repeat,
  storefront,
  wallet,
  warning,
} from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { AmbienteService } from '../core/ambiente.service';
import { AuthService } from '../core/auth.service';
import { ArchivioUtenteService } from '../core/offline/archivio-locale';
import { CodaMovimentiService } from '../core/offline/coda-movimenti.service';
import { SincronizzazioneService } from '../core/offline/sincronizzazione.service';
import { SbloccoBiometricoService, type TimeoutBlocco } from '../core/sblocco-biometrico.service';
import { stessaVersioneSemantica, versioneApp } from '../core/versione';
import { SelettoreAbitazioneComponent } from '../shared/selettore-abitazione/selettore-abitazione.component';
import { StatoOfflineComponent } from '../shared/stato-offline/stato-offline.component';

import { NotificheImpostazioniComponent } from './notifiche-impostazioni.component';

@Component({
  selector: 'app-impostazioni',
  templateUrl: 'impostazioni.page.html',
  imports: [
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonContent,
    IonList,
    IonListHeader,
    IonItem,
    IonIcon,
    IonLabel,
    IonNote,
    IonSkeletonText,
    IonToggle,
    IonSelect,
    IonSelectOption,
    RouterLink,
    SelettoreAbitazioneComponent,
    StatoOfflineComponent,
    NotificheImpostazioniComponent,
  ],
})
export class ImpostazioniPage {
  private readonly auth = inject(AuthService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly router = inject(Router);
  private readonly sblocco = inject(SbloccoBiometricoService);
  private readonly toast = inject(ToastController);
  private readonly alert = inject(AlertController);
  private readonly coda = inject(CodaMovimentiService);
  private readonly archivio = inject(ArchivioUtenteService);
  // Il sincronizzatore serve solo all'uscita.
  private readonly injector = inject(Injector);

  readonly me = this.abitazioneCorrente.me;
  readonly abitazione = this.abitazioneCorrente.abitazione;
  readonly biometriaDisponibile = this.sblocco.disponibile;
  readonly sbloccoAttivo = this.sblocco.attivo;
  readonly timeoutMinuti = this.sblocco.timeoutMinuti;
  readonly inCorso = signal(false);
  readonly versioneApp = versioneApp;
  readonly versioneApi = inject(AmbienteService).versioneApi;
  /** Deploy parziale o PWA in cache: i soli metadati di build diversi non contano. */
  readonly versioniDiverse = computed(() => {
    const api = this.versioneApi();
    return api !== null && !stessaVersioneSemantica(this.versioneApp, api);
  });

  constructor() {
    addIcons({
      personCircle,
      home,
      logOut,
      pricetags,
      business,
      wallet,
      storefront,
      flash,
      fingerPrint,
      repeat,
      warning,
    });
    void this.sblocco.inizializza();
  }

  async cambiaSblocco(evento: ToggleCustomEvent): Promise<void> {
    const toggle = evento.target;
    this.inCorso.set(true);
    try {
      if (!evento.detail.checked) {
        await this.sblocco.disattiva();
        return;
      }
      if (await this.sblocco.attiva()) {
        await this.mostra('Sblocco con impronta / Face ID attivato.', 'success');
      } else {
        // Verifica annullata o fallita: l'opzione resta disattivata.
        toggle.checked = false;
        await this.mostra('Attivazione non riuscita: verifica biometrica annullata o non disponibile.', 'warning');
      }
    } finally {
      this.inCorso.set(false);
    }
  }

  async cambiaTimeout(evento: SelectCustomEvent<TimeoutBlocco>): Promise<void> {
    await this.sblocco.impostaTimeout(evento.detail.value);
  }

  /**
   * Con movimenti non sincronizzati chiede conferma, perché uscendo si eliminano dal dispositivo
   * insieme ai dati salvati dell'utente (un altro account sullo stesso telefono non li vede).
   */
  async esci(): Promise<void> {
    if (!(await this.confermaUscita())) {
      return;
    }
    this.injector.get(SincronizzazioneService).ferma();
    this.coda.svuotaMemoria();
    try {
      await this.archivio.eliminaDatiUtente();
    } catch {
      // Database già aperto altrove: resta, ma è separato per utente.
    }
    await this.auth.esci();
    await this.abitazioneCorrente.reimposta();
    await this.router.navigateByUrl('/login', { replaceUrl: true });
  }

  /** true se si può uscire: coda vuota, "Esci comunque", o "Sincronizza e esci" riuscito del tutto. */
  private async confermaUscita(): Promise<boolean> {
    const n = this.coda.numero();
    if (n === 0) {
      return true;
    }
    const alert = await this.alert.create({
      header: n === 1 ? 'Hai 1 movimento non sincronizzato' : `Hai ${n} movimenti non sincronizzati`,
      message: 'Uscendo verranno persi.',
      buttons: [
        ...(navigator.onLine ? [{ text: 'Sincronizza e esci', role: 'sincronizza' }] : []),
        { text: 'Esci comunque', role: 'destructive' },
        { text: 'Annulla', role: 'cancel' },
      ],
    });
    await alert.present();
    const { role } = await alert.onDidDismiss();
    if (role === 'destructive') {
      return true;
    }
    if (role === 'sincronizza') {
      await this.injector.get(SincronizzazioneService).sincronizza();
      // Se qualcosa è rimasto (da correggere, server non raggiungibile) si chiede di nuovo.
      return this.confermaUscita();
    }
    return false;
  }

  private async mostra(messaggio: string, colore: string): Promise<void> {
    const toast = await this.toast.create({ message: messaggio, duration: 3000, color: colore, position: 'bottom' });
    await toast.present();
  }
}
