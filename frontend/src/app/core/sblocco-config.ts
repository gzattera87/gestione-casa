import { Preferences } from '@capacitor/preferences';

/** Chiave in Preferences della configurazione di sblocco biometrico. */
export const CHIAVE_SBLOCCO = 'sbloccoBiometrico';

/** Chiave in localStorage dell'istante (epoch ms) in cui l'app sbloccata è andata in background. */
export const CHIAVE_NASCOSTO = 'sbloccoNascostoIl';

/** Rimuove la configurazione di sblocco dal dispositivo (usata anche dal logout). */
export async function cancellaConfigSblocco(): Promise<void> {
  localStorage.removeItem(CHIAVE_NASCOSTO);
  await Preferences.remove({ key: CHIAVE_SBLOCCO });
}
