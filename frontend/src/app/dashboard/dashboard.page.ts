import { CurrencyPipe } from '@angular/common';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { RefresherCustomEvent, ViewWillEnter } from '@ionic/angular';
import {
  IonButton,
  IonButtons,
  IonCard,
  IonCardContent,
  IonCardHeader,
  IonCardSubtitle,
  IonCardTitle,
  IonContent,
  IonHeader,
  IonIcon,
  IonItem,
  IonLabel,
  IonList,
  IonNote,
  IonRefresher,
  IonRefresherContent,
  IonSelect,
  IonSelectOption,
  IonSkeletonText,
  IonText,
  IonTitle,
  IonToolbar,
  ToastController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { chevronBack, chevronForward, pieChart, trendingDown, trendingUp } from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type { CostiUnitari, EntrateAnno, SaldiRipartizione, SpeseAnno, UtenzeAnno } from '../core/modelli';
import { RipartizioneService } from '../ripartizione/ripartizione.service';
import { ETICHETTE_MESI, formattaValore } from '../shared/grafici/formati';
import { GraficoBarreComponent } from '../shared/grafici/grafico-barre.component';
import { GraficoLineeComponent } from '../shared/grafici/grafico-linee.component';
import { LookupRicercaDirective } from '../shared/lookup-ricerca/lookup-ricerca.directive';
import { SelettoreAbitazioneComponent } from '../shared/selettore-abitazione/selettore-abitazione.component';
import { StatoOfflineComponent } from '../shared/stato-offline/stato-offline.component';

import type { FiltroCategoria } from './calcoli';
import {
  filtraCosti,
  filtraUtenze,
  formattaVariazione,
  graficiCostoUnitario,
  meseMassimo,
  serieCategorie,
  serieUtenze,
  variazionePercentuale,
} from './calcoli';
import { DashboardService } from './dashboard.service';

interface Variazione {
  testo: string;
  icona: 'trending-up' | 'trending-down' | null;
}

const MESI_ESTESI = [
  'gennaio',
  'febbraio',
  'marzo',
  'aprile',
  'maggio',
  'giugno',
  'luglio',
  'agosto',
  'settembre',
  'ottobre',
  'novembre',
  'dicembre',
];

/** Scheda Dashboard: quanto costa la casa e quanto entra nell'anno scelto, a confronto con l'anno prima. */
@Component({
  selector: 'app-dashboard',
  templateUrl: 'dashboard.page.html',
  styleUrls: ['dashboard.page.scss'],
  imports: [
    CurrencyPipe,
    RouterLink,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonButton,
    IonContent,
    IonRefresher,
    IonRefresherContent,
    IonCard,
    IonCardHeader,
    IonCardTitle,
    IonCardSubtitle,
    IonCardContent,
    IonList,
    IonItem,
    IonLabel,
    IonNote,
    IonIcon,
    IonText,
    IonSkeletonText,
    LookupRicercaDirective,
    IonSelect,
    IonSelectOption,
    GraficoBarreComponent,
    GraficoLineeComponent,
    SelettoreAbitazioneComponent,
    StatoOfflineComponent,
  ],
})
export class DashboardPage implements ViewWillEnter {
  private readonly servizio = inject(DashboardService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly toast = inject(ToastController);

  readonly annoCorrente = new Date().getFullYear();
  readonly anno = signal(this.annoCorrente);
  readonly spese = signal<SpeseAnno | null>(null);
  readonly utenze = signal<UtenzeAnno | null>(null);
  readonly entrate = signal<EntrateAnno | null>(null);
  readonly costi = signal<CostiUnitari | null>(null);
  readonly caricamento = signal(false);

  readonly etichetteMesi = ETICHETTE_MESI;
  private readonly ripartizione = inject(RipartizioneService);

  /** Saldi tra i membri: la card "Conti tra membri" compare solo con la ripartizione attiva. */
  readonly conti = signal<SaldiRipartizione | null>(null);
  readonly mioSaldo = computed(() => {
    const me = this.abitazioneCorrente.me()?.id;
    return this.conti()?.membri.find((m) => m.utenteId === me)?.saldo ?? null;
  });

  /** Filtro scelto per il costo utenze mensile e il costo unitario. */
  readonly categoriaScelta = signal<FiltroCategoria>('tutte');

  /** Il filtro applicato: "tutte" anche quando la categoria scelta non ha dati nei due anni mostrati. */
  readonly filtro = computed<FiltroCategoria>(() => {
    const scelta = this.categoriaScelta();
    return this.utenze()?.categorie?.some((c) => c.id === scelta) ? scelta : 'tutte';
  });

  /** Totale, variazione e conguagli di ogni categoria di utenza. */
  readonly categorie = computed(() =>
    (this.utenze()?.categorie ?? []).map((c) => ({ ...c, variazione: variazione(c.totale, c.totaleAnnoPrecedente) })),
  );

  /** Almeno una bolletta dei due anni è di un'utenza con categoria. */
  readonly haCategorie = computed(() => this.categorie().some((c) => c.id !== null));

  private readonly utenzeFiltrate = computed(() => {
    const u = this.utenze();
    return u ? filtraUtenze(u, this.filtro()) : null;
  });

  /** Il grafico mensile si mostra con bollette nell'anno, o col filtro attivo per il confronto. */
  readonly mostraGraficoUtenze = computed(
    () => this.filtro() !== 'tutte' || (this.utenzeFiltrate()?.utenze.length ?? 0) > 0,
  );

  private richiesta = 0;
  private primoIngresso = true;

  /** Né uscite, né bollette, né entrate nell'anno: al posto dei grafici, un invito a registrarle. */
  readonly vuota = computed(() => {
    const spese = this.spese();
    const utenze = this.utenze();
    const entrate = this.entrate();
    return (
      spese !== null &&
      utenze !== null &&
      entrate !== null &&
      spese.categorie.length === 0 &&
      utenze.utenze.length === 0 &&
      entrate.categorie.length === 0
    );
  });

  readonly variazioneSpese = computed(() => {
    const s = this.spese();
    return s ? variazione(s.totale, s.totaleAnnoPrecedente) : null;
  });

  readonly variazioneEntrate = computed(() => {
    const e = this.entrate();
    return e ? variazione(e.totale, e.totaleAnnoPrecedente) : null;
  });

  readonly serieEntrate = computed(() => {
    const e = this.entrate();
    return e ? serieCategorie(e) : [];
  });

  readonly confrontoEntrate = computed(() => {
    const e = this.entrate();
    return e ? { nome: String(e.anno - 1), valori: e.mesi.map((m) => m.totaleAnnoPrecedente) } : null;
  });

  readonly descrizioneEntrate = computed(() => {
    const e = this.entrate();
    return e
      ? descrizioneAnno(
          `Entrate mensili ${e.anno} per categoria`,
          e.mesi.map((m) => m.totale),
          e.totale,
        )
      : '';
  });

  readonly variazioneUtenze = computed(() => {
    const u = this.utenze();
    return u ? variazione(u.totale, u.totaleAnnoPrecedente) : null;
  });

  readonly serieSpese = computed(() => {
    const s = this.spese();
    return s ? serieCategorie(s) : [];
  });

  readonly confrontoSpese = computed(() => {
    const s = this.spese();
    return s ? { nome: String(s.anno - 1), valori: s.mesi.map((m) => m.totaleAnnoPrecedente) } : null;
  });

  readonly serieUtenze = computed(() => {
    const u = this.utenzeFiltrate();
    return u ? serieUtenze(u) : [];
  });

  readonly confrontoUtenze = computed(() => {
    const u = this.utenzeFiltrate();
    return u ? { nome: String(u.anno - 1), valori: u.mesi.map((m) => m.totaleAnnoPrecedente) } : null;
  });

  readonly graficiCosti = computed(() => graficiCostoUnitario(filtraCosti(this.costi()?.serie ?? [], this.filtro())));

  /** Totale più alto tra i membri: la barra di ciascuno è proporzionale a questo. */
  readonly massimoMembri = computed(() => Math.max(0, ...(this.spese()?.membri.map((m) => m.totale) ?? [])));

  readonly descrizioneSpese = computed(() => {
    const s = this.spese();
    return s
      ? descrizioneAnno(
          `Spesa mensile ${s.anno} per categoria`,
          s.mesi.map((m) => m.totale),
          s.totale,
        )
      : '';
  });

  readonly descrizioneUtenze = computed(() => {
    const u = this.utenzeFiltrate();
    return u
      ? descrizioneAnno(
          `Costo utenze ${u.anno} per mese di consumo`,
          u.mesi.map((m) => m.totale),
          u.totale,
        )
      : '';
  });

  constructor() {
    addIcons({ chevronBack, chevronForward, pieChart, trendingDown, trendingUp });

    // Le categorie sono dell'abitazione: cambiandola il filtro torna a "Tutte".
    effect(() => {
      this.abitazioneCorrente.abitazioneId();
      untracked(() => this.categoriaScelta.set('tutte'));
    });

    // Ricarica quando cambiano abitazione o anno.
    effect(() => {
      const abitazioneId = this.abitazioneCorrente.abitazioneId();
      const anno = this.anno();
      if (abitazioneId !== null) {
        untracked(() => void this.carica(anno));
      }
    });
  }

  /** Al ritorno sulla scheda: movimenti e bollette possono essere cambiati altrove. */
  ionViewWillEnter(): void {
    if (this.primoIngresso) {
      this.primoIngresso = false;
      return;
    }
    if (this.abitazioneCorrente.abitazioneId() !== null) {
      void this.carica(this.anno());
    }
  }

  spostaAnno(delta: number): void {
    this.anno.update((a) => Math.min(this.annoCorrente, a + delta));
  }

  async aggiorna(evento: RefresherCustomEvent): Promise<void> {
    await this.carica(this.anno());
    await evento.target.complete();
  }

  descrizioneCosti(etichettaUnita: string, nomi: string[]): string {
    return `Costo unitario in ${etichettaUnita} per bolletta: ${nomi.join(', ')}`;
  }

  larghezzaMembro(totale: number): number {
    const massimo = this.massimoMembri();
    return massimo > 0 ? Math.round((totale / massimo) * 100) : 0;
  }

  /** Card "Conti tra membri": un errore qui non deve disturbare il resto della dashboard. */
  private async caricaConti(): Promise<void> {
    try {
      const impostazioni = await this.ripartizione.impostazioni();
      this.conti.set(impostazioni.attiva ? await this.ripartizione.saldi() : null);
    } catch {
      this.conti.set(null);
    }
  }

  private async carica(anno: number): Promise<void> {
    const numero = ++this.richiesta;
    this.caricamento.set(true);
    void this.caricaConti();
    try {
      const [spese, entrate, utenze, costi] = await Promise.all([
        this.servizio.spese(anno),
        this.servizio.entrate(anno),
        this.servizio.utenze(anno),
        this.servizio.costiUnitari(),
      ]);
      if (numero !== this.richiesta) {
        return; // Risposta superata da una richiesta più recente.
      }
      this.spese.set(spese);
      this.entrate.set(entrate);
      this.utenze.set(utenze);
      this.costi.set(costi);
    } catch (errore) {
      if (numero === this.richiesta) {
        await this.mostraErrore(errore, anno);
      }
    } finally {
      if (numero === this.richiesta) {
        this.caricamento.set(false);
      }
    }
  }

  private async mostraErrore(errore: unknown, anno: number): Promise<void> {
    const toast = await this.toast.create({
      message: messaggioErrore(errore),
      duration: 5000,
      color: 'danger',
      buttons: [{ text: 'Riprova', handler: () => void this.carica(anno) }],
    });
    await toast.present();
  }
}

function variazione(attuale: number, precedente: number): Variazione | null {
  const percentuale = variazionePercentuale(attuale, precedente);
  if (percentuale === null) {
    return null;
  }
  const arrotondata = Math.round(percentuale * 10) / 10;
  return {
    testo: formattaVariazione(percentuale),
    icona: arrotondata > 0 ? 'trending-up' : arrotondata < 0 ? 'trending-down' : null,
  };
}

/** "Spesa mensile 2027 per categoria: totale 12.600,00 €, mese più alto gennaio con 1.400,00 €." */
function descrizioneAnno(titolo: string, valori: number[], totale: number): string {
  const indice = meseMassimo(valori);
  const massimo =
    indice === null ? '' : `, mese più alto ${MESI_ESTESI[indice]} con ${formattaValore(valori[indice] ?? 0)}`;
  return `${titolo}: totale ${formattaValore(totale)}${massimo}.`;
}
