import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import {
  IonBackButton,
  IonBadge,
  IonButton,
  IonButtons,
  IonCheckbox,
  IonContent,
  IonHeader,
  IonIcon,
  IonItem,
  IonLabel,
  IonList,
  IonNote,
  IonSpinner,
  IonText,
  IonTitle,
  IonToolbar,
  ToastController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { checkmarkCircleOutline, cloudOfflineOutline, downloadOutline, documentOutline } from 'ionicons/icons';

import { messaggioErrore } from '../../core/errori';
import { ConnettivitaService } from '../../core/offline/connettivita.service';

import {
  type AnteprimaImportazione,
  type EsitoImportazione,
  ImportazioneService,
  type RigaAnteprima,
} from './importazione.service';

/** Pagina a passi: modello, caricamento del file, anteprima con conferma ed esito. */
@Component({
  selector: 'app-importazione',
  templateUrl: 'importazione.page.html',
  styleUrls: ['importazione.page.scss'],
  imports: [
    CurrencyPipe,
    DatePipe,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonBackButton,
    IonButton,
    IonContent,
    IonIcon,
    IonList,
    IonItem,
    IonLabel,
    IonNote,
    IonBadge,
    IonCheckbox,
    IonText,
    IonSpinner,
  ],
})
export class ImportazionePage {
  private readonly servizio = inject(ImportazioneService);
  private readonly connettivita = inject(ConnettivitaService);
  private readonly toast = inject(ToastController);
  private readonly router = inject(Router);

  readonly online = this.connettivita.online;
  readonly anteprima = signal<AnteprimaImportazione | null>(null);
  readonly nomeFile = signal<string | null>(null);
  readonly esito = signal<(EsitoImportazione & { anno: number; mese: number }) | null>(null);
  readonly occupato = signal(false);
  readonly errore = signal<string | null>(null);

  /** Numeri di riga selezionati per l'importazione. */
  private readonly selezionate = signal<ReadonlySet<number>>(new Set());

  readonly righeSelezionate = computed(() => {
    const scelte = this.selezionate();
    return (this.anteprima()?.righe ?? []).filter((r) => r.dati !== null && scelte.has(r.riga));
  });
  readonly riepilogo = computed(() => {
    const righe = this.righeSelezionate();
    const somma = (tipo: string) =>
      righe.filter((r) => r.dati?.tipo === tipo).reduce((totale, r) => totale + (r.dati?.importo ?? 0), 0);
    return { numero: righe.length, entrate: somma('Entrata'), uscite: somma('Uscita') };
  });
  readonly righeErrore = computed(() => this.anteprima()?.righeErrore ?? 0);
  /** "Importa" è abilitato solo senza righe in errore, con almeno una riga scelta e online. */
  readonly puoImportare = computed(
    () => this.online() && !this.occupato() && this.righeErrore() === 0 && this.riepilogo().numero > 0,
  );

  constructor() {
    addIcons({ checkmarkCircleOutline, cloudOfflineOutline, downloadOutline, documentOutline });
  }

  async scaricaModello(): Promise<void> {
    await this.esegui(() => this.servizio.scaricaModello());
  }

  async fileScelto(evento: Event): Promise<void> {
    const campo = evento.target as HTMLInputElement;
    const file = campo.files?.[0];
    campo.value = '';
    if (!file) {
      return;
    }
    this.anteprima.set(null);
    this.nomeFile.set(file.name);
    await this.esegui(async () => {
      const anteprima = await this.servizio.anteprima(file);
      this.anteprima.set(anteprima);
      // I possibili duplicati arrivano deselezionati: si importano solo se l'utente li sceglie.
      this.selezionate.set(new Set(anteprima.righe.filter((r) => r.stato === 'Valida').map((r) => r.riga)));
    });
  }

  selezionata(riga: RigaAnteprima): boolean {
    return this.selezionate().has(riga.riga);
  }

  alterna(riga: RigaAnteprima, scelta: boolean): void {
    const nuove = new Set(this.selezionate());
    if (scelta) {
      nuove.add(riga.riga);
    } else {
      nuove.delete(riga.riga);
    }
    this.selezionate.set(nuove);
  }

  async importa(): Promise<void> {
    if (!this.puoImportare()) {
      return;
    }
    const righe = this.righeSelezionate().map((r) => r.dati!);
    await this.esegui(async () => {
      const risultato = await this.servizio.conferma(righe);
      const primo = [...righe].sort((a, b) => a.data.localeCompare(b.data))[0];
      this.esito.set({ ...risultato, anno: Number(primo.data.slice(0, 4)), mese: Number(primo.data.slice(5, 7)) });
      this.anteprima.set(null);
    });
  }

  vaiAiMovimenti(): void {
    const esito = this.esito();
    const query = esito ? { anno: esito.anno, mese: esito.mese } : {};
    void this.router.navigate(['/tabs/movimenti'], { queryParams: query });
  }

  nuovaImportazione(): void {
    this.esito.set(null);
    this.anteprima.set(null);
    this.nomeFile.set(null);
    this.errore.set(null);
  }

  etichettaStato(stato: RigaAnteprima['stato']): string {
    return stato === 'PossibileDuplicato' ? 'Possibile duplicato' : stato === 'Errore' ? 'Errore' : 'Valida';
  }

  private async esegui(azione: () => Promise<void>): Promise<void> {
    if (this.occupato() || !this.online()) {
      return;
    }
    this.occupato.set(true);
    this.errore.set(null);
    try {
      await azione();
    } catch (e) {
      this.errore.set(messaggioErrore(e));
      const avviso = await this.toast.create({ message: messaggioErrore(e), duration: 4000, color: 'danger' });
      await avviso.present();
    } finally {
      this.occupato.set(false);
    }
  }
}
