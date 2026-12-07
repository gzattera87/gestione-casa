import { Share } from '@capacitor/share';

export type EsitoCondivisione = 'condiviso' | 'copiato' | 'annullato';

/**
 * Condivide il link con il foglio di condivisione nativo (Capacitor Share, che sul web usa
 * la Web Share API). Dove non è disponibile, copia il link negli appunti.
 */
export async function condividiLink(titolo: string, testo: string, link: string): Promise<EsitoCondivisione> {
  if ((await Share.canShare()).value) {
    try {
      await Share.share({ title: titolo, text: testo, url: link, dialogTitle: titolo });
      return 'condiviso';
    } catch {
      // Foglio di condivisione chiuso dall'utente.
      return 'annullato';
    }
  }
  await navigator.clipboard.writeText(`${testo} ${link}`);
  return 'copiato';
}
