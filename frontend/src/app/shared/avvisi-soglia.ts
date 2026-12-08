import type { ToastController } from '@ionic/angular';

import type { AvvisoSoglia } from '../core/modelli';

import { formattaValore } from './grafici/formati';

/**
 * Testo di un avviso soglia: "Spesa alimentare: 250,00 € su 300,00 € questo mese (83%)";
 * "quest'anno" per le soglie annuali, "oltre la soglia" quando la spesa la supera.
 */
export function testoAvviso(avviso: AvvisoSoglia): string {
  const periodo = avviso.periodo === 'Mensile' ? 'questo mese' : "quest'anno";
  const oltre = avviso.superata ? ', oltre la soglia' : '';
  return (
    `${avviso.categoriaNome}: ${formattaValore(avviso.speso)} su ${formattaValore(avviso.importoSoglia)} ` +
    `${periodo} (${avviso.percentualeRaggiunta}%${oltre})`
  );
}

/** Tutti gli avvisi in un solo messaggio, uno per riga; null se non ce ne sono. */
export function testoAvvisi(avvisi: readonly AvvisoSoglia[] | null | undefined): string | null {
  return avvisi?.length ? avvisi.map(testoAvviso).join('\n') : null;
}

/** Mostra gli avvisi in un toast di warning non bloccante (5 s); niente se non ce ne sono. */
export async function mostraAvvisiSoglia(
  toast: ToastController,
  avvisi: readonly AvvisoSoglia[] | null | undefined,
): Promise<void> {
  const messaggio = testoAvvisi(avvisi);
  if (messaggio === null) {
    return;
  }
  const t = await toast.create({
    message: messaggio,
    duration: 5000,
    color: 'warning',
    position: 'bottom',
    cssClass: 'avvisi-soglia',
  });
  await t.present();
}
