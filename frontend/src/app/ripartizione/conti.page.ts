import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { ViewWillEnter } from '@ionic/angular';
import {
  AlertController,
  IonBackButton,
  IonBadge,
  IonButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonIcon,
  IonItem,
  IonItemOption,
  IonItemOptions,
  IonItemSliding,
  IonLabel,
  IonList,
  IonListHeader,
  IonNote,
  IonSkeletonText,
  IonText,
  IonTitle,
  IonToolbar,
  ModalController,
  ToastController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { add, arrowForward, chevronBack, chevronForward, trash } from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type {
  DettaglioRipartizione,
  ImpostazioniRipartizione,
  Regolamento,
  SaldiRipartizione,
  SaldoMembro,
  Trasferimento,
} from '../core/modelli';
import { serveConnessione } from '../shared/serve-connessione';

import type { PersonaConti, PropostaRegolamento } from './regolamento-modale.component';
import { RegolamentoModaleComponent } from './regolamento-modale.component';
import { RipartizioneService } from './ripartizione.service';

interface Mese {
  anno: number;
  /** 1-12 */
  mese: number;
}

/**
 * "Conti tra membri" dell'abitazione corrente: saldo di ogni membro, trasferimenti suggeriti
 * ("Segna come regolato" apre il regolamento già compilato), regolamenti e dettaglio mensile per membro.
 */
@Component({
  selector: 'app-conti',
  templateUrl: 'conti.page.html',
  imports: [
    CurrencyPipe,
    DatePipe,
    RouterLink,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonBackButton,
    IonButton,
    IonBadge,
    IonContent,
    IonList,
    IonListHeader,
    IonItem,
    IonItemSliding,
    IonItemOptions,
    IonItemOption,
    IonIcon,
    IonLabel,
    IonNote,
    IonText,
    IonSkeletonText,
  ],
})
export class ContiPage implements ViewWillEnter {
  private readonly servizio = inject(RipartizioneService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly modali = inject(ModalController);
  private readonly alert = inject(AlertController);
  private readonly toast = inject(ToastController);

  readonly impostazioni = signal<ImpostazioniRipartizione | null>(null);
  readonly saldi = signal<SaldiRipartizione | null>(null);
  readonly regolamenti = signal<Regolamento[]>([]);

  /** Membro di cui si guarda il dettaglio, e il mese. */
  readonly selezionato = signal<SaldoMembro | null>(null);
  readonly meseDettaglio = signal<Mese>(meseDi(new Date()));
  readonly dettaglio = signal<DettaglioRipartizione | null>(null);

  readonly abitazioneId = this.abitazioneCorrente.abitazioneId;
  readonly primoDelMese = computed(() => new Date(this.meseDettaglio().anno, this.meseDettaglio().mese - 1, 1));

  /** Chi può dare o ricevere un regolamento: membri attuali ed ex membri con saldo aperto. */
  readonly persone = computed<PersonaConti[]>(() =>
    (this.saldi()?.membri ?? []).map((m) => ({ utenteId: m.utenteId, nome: m.nome })),
  );

  private primoIngresso = true;

  constructor() {
    addIcons({ add, arrowForward, chevronBack, chevronForward, trash });

    effect(() => {
      if (this.abitazioneCorrente.abitazioneId() !== null) {
        untracked(() => {
          this.selezionato.set(null);
          void this.carica();
        });
      }
    });
    effect(() => {
      const membro = this.selezionato();
      const mese = this.meseDettaglio();
      untracked(() => void this.caricaDettaglio(membro, mese));
    });
  }

  ionViewWillEnter(): void {
    if (this.primoIngresso) {
      this.primoIngresso = false;
      return;
    }
    void this.carica();
  }

  /** Colore del saldo: verde chi deve ricevere, rosso chi deve dare. */
  colore(saldo: number): string {
    return saldo > 0 ? 'success' : saldo < 0 ? 'danger' : 'medium';
  }

  seleziona(membro: SaldoMembro): void {
    this.selezionato.set(this.selezionato()?.utenteId === membro.utenteId ? null : membro);
  }

  spostaMese(delta: number): void {
    this.meseDettaglio.update(({ anno, mese }) => meseDi(new Date(anno, mese - 1 + delta, 1)));
  }

  /** "Segna come regolato": regolamento compilato con il trasferimento suggerito e la data di oggi. */
  regola(trasferimento: Trasferimento): Promise<void> {
    return this.apriRegolamento(null, {
      daUtenteId: trasferimento.daUtenteId,
      aUtenteId: trasferimento.aUtenteId,
      importo: trasferimento.importo,
    });
  }

  async apriRegolamento(
    regolamento: Regolamento | null = null,
    proposta: PropostaRegolamento | null = null,
  ): Promise<void> {
    if (await serveConnessione(this.toast)) {
      return;
    }
    const modale = await this.modali.create({
      component: RegolamentoModaleComponent,
      componentProps: { regolamento, proposta, persone: this.persone() },
    });
    await modale.present();
    const { role } = await modale.onWillDismiss();
    if (role === 'salvato') {
      await this.carica();
    }
  }

  async eliminaRegolamento(regolamento: Regolamento, sliding: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding.close();
    const alert = await this.alert.create({
      header: 'Eliminare il regolamento?',
      message: `${regolamento.daNome} → ${regolamento.aNome}`,
      buttons: [
        { text: 'Annulla', role: 'cancel' },
        { text: 'Elimina', role: 'destructive' },
      ],
    });
    await alert.present();
    if ((await alert.onDidDismiss()).role !== 'destructive') {
      return;
    }
    try {
      await this.servizio.eliminaRegolamento(regolamento.id);
      await this.carica();
    } catch (errore) {
      await this.mostraErrore(errore);
    }
  }

  private async carica(): Promise<void> {
    try {
      const [impostazioni, saldi, regolamenti] = await Promise.all([
        this.servizio.impostazioni(),
        this.servizio.saldi(),
        this.servizio.regolamenti(),
      ]);
      this.impostazioni.set(impostazioni);
      this.saldi.set(saldi);
      this.regolamenti.set(regolamenti);
      const selezionato = this.selezionato();
      if (selezionato) {
        this.selezionato.set(saldi.membri.find((m) => m.utenteId === selezionato.utenteId) ?? null);
      }
    } catch (errore) {
      await this.mostraErrore(errore);
    }
  }

  private async caricaDettaglio(membro: SaldoMembro | null, mese: Mese): Promise<void> {
    this.dettaglio.set(null);
    if (!membro) {
      return;
    }
    try {
      const dettaglio = await this.servizio.dettaglio(membro.utenteId, mese.anno, mese.mese);
      if (this.selezionato()?.utenteId === membro.utenteId) {
        this.dettaglio.set(dettaglio);
      }
    } catch (errore) {
      await this.mostraErrore(errore);
    }
  }

  private async mostraErrore(errore: unknown): Promise<void> {
    const toast = await this.toast.create({ message: messaggioErrore(errore), duration: 3000, color: 'danger' });
    await toast.present();
  }
}

function meseDi(data: Date): Mese {
  return { anno: data.getFullYear(), mese: data.getMonth() + 1 };
}
