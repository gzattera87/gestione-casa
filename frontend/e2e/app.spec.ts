import { expect, test } from '@playwright/test';

test('senza sessione la radice porta al login', async ({ page }) => {
  await page.goto('/');
  await expect(page).toHaveURL(/\/login$/);
  await expect(page.getByRole('button', { name: 'Accedi con Google' })).toBeVisible();
});

test("un link d'invito senza sessione porta al login", async ({ page }) => {
  await page.goto('/invito/codice-di-prova');
  await expect(page).toHaveURL(/\/login$/);
  await expect(page.getByRole('button', { name: 'Accedi con Google' })).toBeVisible();
});
