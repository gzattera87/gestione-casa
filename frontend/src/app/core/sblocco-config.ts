import { Preferences } from '@capacitor/preferences';

/** Chiave in Preferences della configurazione di sblocco biometrico. */
export const CHIAVE_SBLOCCO = 'sbloccoBiometrico';

/** Rimuove la configurazione di sblocco dal dispositivo (usata anche dal logout). */
export async function cancellaConfigSblocco(): Promise<void> {
  await Preferences.remove({ key: CHIAVE_SBLOCCO });
}
