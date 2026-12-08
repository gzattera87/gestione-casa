import type { IonItemSliding, ToastController } from '@ionic/angular';

/** Testo mostrato per le azioni che richiedono il server, tentate offline. */
export const SERVE_CONNESSIONE = 'Serve la connessione';

/**
 * Per le azioni che modificano dati sul server (bollette, pagamenti, anagrafiche, inviti...):
 * offline mostra "Serve la connessione" e restituisce true, così l'azione non parte e nulla
 * viene salvato. Offline si possono solo registrare nuovi movimenti (docs/offline.md).
 */
export async function serveConnessione(toast: ToastController, sliding?: IonItemSliding | null): Promise<boolean> {
  if (navigator.onLine) {
    return false;
  }
  await sliding?.close();
  const avviso = await toast.create({
    message: SERVE_CONNESSIONE,
    duration: 3000,
    color: 'medium',
    position: 'bottom',
  });
  await avviso.present();
  return true;
}
