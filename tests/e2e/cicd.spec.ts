import { expect, test } from '@playwright/test';
import { openSection, openWithTheRail } from './app';

test('the CI/CD section opens its overview and Hosting serves the Bicep file', async ({ page }) => {
  await openWithTheRail(page);
  const nav = page.getByRole('navigation', { name: 'Project documents' });
  await openSection(nav, 'CI/CD');
  await nav.getByRole('button', { name: 'CI/CD overview' }).click();
  await expect(
    page.getByRole('dialog').getByRole('heading', { level: 1, name: 'CI/CD' })
  ).toBeVisible();
  await page.keyboard.press('Escape');

  // The records live in one collapsed index now (ADR-029); open it first.
  await openSection(nav, 'Decision Records');
  await nav.getByRole('button', { name: 'ADR: The deploy pipeline' }).click();
  await expect(
    page.getByRole('dialog').getByRole('heading', { level: 1, name: 'ADR: The deploy pipeline' })
  ).toBeVisible();
  await page.keyboard.press('Escape');

  await expect(nav.getByRole('link', { name: 'CI runs on GitHub' })).toHaveAttribute(
    'href',
    'https://github.com/SteveStout/TheYard/actions'
  );

  await openSection(nav, 'Hosting');
  await nav.getByRole('button', { name: 'Infrastructure (Bicep)' }).click();
  await expect(
    page.getByRole('dialog').getByRole('heading', { level: 1, name: 'infra/main.bicep' })
  ).toBeVisible();
});
