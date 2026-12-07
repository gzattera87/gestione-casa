import { Preferences } from '@capacitor/preferences';

const CHIAVE = 'invitoInSospeso';

/** Codice di un invito aperto prima del login: si riprende dopo l'accesso. */
export async function salvaInvitoInSospeso(codice: string): Promise<void> {
  await Preferences.set({ key: CHIAVE, value: codice });
}

/** Restituisce e dimentica il codice in sospeso, se c'è. */
export async function prendiInvitoInSospeso(): Promise<string | null> {
  const { value } = await Preferences.get({ key: CHIAVE });
  if (value !== null) {
    await Preferences.remove({ key: CHIAVE });
  }
  return value;
}
