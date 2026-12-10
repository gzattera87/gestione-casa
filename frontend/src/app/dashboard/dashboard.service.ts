import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { CostiUnitari, EntrateAnno, SpeseAnno, UtenzeAnno } from '../core/modelli';

/** Statistiche dell'abitazione corrente: /api/v1/abitazioni/{id}/dashboard/... */
@Injectable({ providedIn: 'root' })
export class DashboardService {
  private readonly http = inject(HttpClient);
  private readonly abitazione = inject(AbitazioneCorrenteService);

  /** Uscite dell'anno per mese e categoria, con l'anno precedente e la spesa per membro. */
  spese(anno: number): Promise<SpeseAnno> {
    return firstValueFrom(this.http.get<SpeseAnno>(this.url('spese'), { params: { anno } }));
  }

  /** Entrate sue e condivise dell'anno per mese e categoria, con l'anno precedente. */
  entrate(anno: number): Promise<EntrateAnno> {
    return firstValueFrom(this.http.get<EntrateAnno>(this.url('entrate'), { params: { anno } }));
  }

  /** Costo delle bollette ripartito per mese di competenza, con l'anno precedente. */
  utenze(anno: number): Promise<UtenzeAnno> {
    return firstValueFrom(this.http.get<UtenzeAnno>(this.url('utenze'), { params: { anno } }));
  }

  /** Costo unitario per bolletta; mesi `yyyy-MM`, senza estremi gli ultimi 24 mesi. */
  costiUnitari(dal?: string, al?: string): Promise<CostiUnitari> {
    let params = new HttpParams();
    if (dal) {
      params = params.set('dal', dal);
    }
    if (al) {
      params = params.set('al', al);
    }
    return firstValueFrom(this.http.get<CostiUnitari>(this.url('costi-unitari'), { params }));
  }

  private url(risorsa: string): string {
    return this.abitazione.urlApi(`dashboard/${risorsa}`);
  }
}
