import { type Locator, type Page, expect } from '@playwright/test';

/** Apre un campo con ricerca, cerca e sceglie la voce. */
export async function scegliVoce(page: Page, campo: Locator, voce: string, cercato = voce): Promise<void> {
  await campo.click();
  const elenco = page.locator('app-scelta-modale');
  await elenco.locator('ion-searchbar input').fill(cercato);
  await elenco.locator('ion-radio').filter({ hasText: voce }).click();
  await expect(elenco).toHaveCount(0);
}
