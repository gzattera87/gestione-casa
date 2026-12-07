import { addIcons } from 'ionicons';
import {
  addCircle,
  airplane,
  bag,
  barbell,
  briefcase,
  build,
  business,
  cafe,
  car,
  card,
  cart,
  cash,
  ellipsisHorizontalCircle,
  flame,
  flash,
  gameController,
  gift,
  happy,
  heart,
  home,
  medkit,
  paw,
  phonePortrait,
  receipt,
  restaurant,
  school,
  shirt,
  trendingUp,
  wallet,
  water,
  wifi,
} from 'ionicons/icons';

import type { TipoModalita } from '../core/modelli';

/** Icone Ionicons proposte per categorie e modalità di pagamento (nome kebab-case → icona). */
const ICONE = {
  'add-circle': addCircle,
  airplane,
  bag,
  barbell,
  briefcase,
  build,
  business,
  cafe,
  car,
  card,
  cart,
  cash,
  'ellipsis-horizontal-circle': ellipsisHorizontalCircle,
  flame,
  flash,
  'game-controller': gameController,
  gift,
  happy,
  heart,
  home,
  medkit,
  paw,
  'phone-portrait': phonePortrait,
  receipt,
  restaurant,
  school,
  shirt,
  'trending-up': trendingUp,
  wallet,
  water,
  wifi,
};

export const NOMI_ICONE = Object.keys(ICONE);

/** Colori proposti per le categorie (#RRGGBB, gli stessi usati dai dati iniziali). */
export const COLORI = [
  '#2E7D32',
  '#558B2F',
  '#00897B',
  '#1565C0',
  '#8E24AA',
  '#C62828',
  '#EF6C00',
  '#F9A825',
  '#6D4C41',
  '#546E7A',
];

export const ETICHETTE_TIPO_MODALITA: Record<TipoModalita, string> = {
  Conto: 'Conto',
  Carta: 'Carta',
  Contanti: 'Contanti',
  PortafoglioDigitale: 'Portafoglio digitale',
  Altro: 'Altro',
};

export const ICONA_TIPO_MODALITA: Record<TipoModalita, string> = {
  Conto: 'business',
  Carta: 'card',
  Contanti: 'cash',
  PortafoglioDigitale: 'phone-portrait',
  Altro: 'wallet',
};

/** Registra le icone del catalogo, che i template usano per nome. */
export function registraIconeAnagrafiche(): void {
  addIcons(ICONE);
}
