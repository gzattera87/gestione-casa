import { Preferences } from '@capacitor/preferences';

import { prendiInvitoInSospeso, salvaInvitoInSospeso } from './invito-in-sospeso';

describe('invito in sospeso', () => {
  beforeEach(() => Preferences.clear());

  it('restituisce il codice salvato una sola volta', async () => {
    await salvaInvitoInSospeso('abc');

    expect(await prendiInvitoInSospeso()).toBe('abc');
    expect(await prendiInvitoInSospeso()).toBeNull();
  });

  it('senza invito restituisce null', async () => {
    expect(await prendiInvitoInSospeso()).toBeNull();
  });
});
