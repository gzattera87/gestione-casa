import { addIcons } from 'ionicons';
import { business, call, ellipsisHorizontalCircle, flame, flash, trashBin, water, wifi } from 'ionicons/icons';

import type { TipoUtenza, UnitaMisura } from '../core/modelli';

export const ETICHETTE_TIPO_UTENZA: Record<TipoUtenza, string> = {
  Luce: 'Luce',
  Gas: 'Gas',
  Acqua: 'Acqua',
  Internet: 'Internet',
  Telefono: 'Telefono',
  Rifiuti: 'Rifiuti (TARI)',
  Condominio: 'Condominio',
  Altro: 'Altro',
};

export const ICONA_TIPO_UTENZA: Record<TipoUtenza, string> = {
  Luce: 'flash',
  Gas: 'flame',
  Acqua: 'water',
  Internet: 'wifi',
  Telefono: 'call',
  Rifiuti: 'trash-bin',
  Condominio: 'business',
  Altro: 'ellipsis-horizontal-circle',
};

export const COLORE_TIPO_UTENZA: Record<TipoUtenza, string> = {
  Luce: '#F9A825',
  Gas: '#EF6C00',
  Acqua: '#1565C0',
  Internet: '#8E24AA',
  Telefono: '#00897B',
  Rifiuti: '#558B2F',
  Condominio: '#6D4C41',
  Altro: '#546E7A',
};

/** Simbolo dell'unità, usato come suffisso del consumo ('' per Nessuna). */
export const SIMBOLO_UNITA: Record<UnitaMisura, string> = {
  Nessuna: '',
  kWh: 'kWh',
  Smc: 'Smc',
  MetriCubi: 'm³',
  Litri: 'l',
};

export const ETICHETTE_UNITA: Record<UnitaMisura, string> = {
  Nessuna: 'Nessuna (a canone)',
  kWh: 'kWh',
  Smc: 'Smc',
  MetriCubi: 'm³',
  Litri: 'Litri',
};

/** Unità proposta per tipo, come fa il server: kWh luce, Smc gas, m³ acqua, nessuna altrimenti. */
export function unitaPredefinita(tipo: TipoUtenza): UnitaMisura {
  switch (tipo) {
    case 'Luce':
      return 'kWh';
    case 'Gas':
      return 'Smc';
    case 'Acqua':
      return 'MetriCubi';
    default:
      return 'Nessuna';
  }
}

/** Registra le icone dei tipi di utenza, che i template usano per nome. */
export function registraIconeUtenze(): void {
  addIcons({
    flash,
    flame,
    water,
    wifi,
    call,
    'trash-bin': trashBin,
    business,
    'ellipsis-horizontal-circle': ellipsisHorizontalCircle,
  });
}
