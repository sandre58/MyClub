import { expect, type Page, test } from '@playwright/test';
import {
  createSwissCaseFeedCompetition,
  playSourceAndApplyQualification,
} from './hostSeed';

function phaseSelect(page: Page, name: string) {
  return page.locator('button.structure-topology__select').filter({
    has: page.locator('.structure-topology__tile-name', {
      hasText: new RegExp(`^${name}$`),
    }),
  });
}

test.describe('Play’Up business (Host + PostgreSQL) — Swiss case feeds', () => {
  test.describe.configure({ mode: 'serial' });

  test('Qualification — case S1, schematic feed, resolution and manual lock', async ({
    page,
    request,
  }) => {
    const feed = await createSwissCaseFeedCompetition(request);
    await page.goto(`/competitions/${feed.competitionId}/structure`);

    await phaseSelect(page, 'Source').click();
    await page.getByRole('button', { name: 'Ajouter une sortie' }).click();
    const dialog = page.getByRole('dialog', {
      name: /Qualifications — Source/,
    });
    await dialog
      .getByRole('button', { name: 'Ajouter une qualification' })
      .click();
    await dialog.getByRole('checkbox', { name: 'Suisse' }).click();
    await dialog.getByRole('radio', { name: 'Place' }).click();
    await dialog
      .getByRole('combobox', { name: /Place pour 1er du classement général/ })
      .click();
    await page.getByRole('option', { name: 'S1', exact: true }).click();
    await dialog.getByRole('button', { name: 'Enregistrer' }).click();
    await expect(dialog).toBeHidden();

    await phaseSelect(page, 'Suisse').click();
    const slot = page.locator('[data-slot-key="S1"]');
    await expect(slot).toContainText('1er du classement');
    await expect(slot).not.toHaveClass(/schematic-slot--interactive/);

    await playSourceAndApplyQualification(
      request,
      feed.competitionId,
      feed.sourceId,
      feed.alphaId,
    );
    await page.reload();
    await phaseSelect(page, 'Suisse').click();
    await expect(slot).toContainText(feed.alphaName);
    await expect(slot.locator('button')).toHaveCount(0);
  });

  test('Progression — winner mapped onto Exempt S3', async ({
    page,
    request,
  }) => {
    const feed = await createSwissCaseFeedCompetition(request);
    await page.goto(`/competitions/${feed.competitionId}/structure`);

    await phaseSelect(page, 'Coupe').click();
    await page.getByRole('button', { name: 'Ajouter une sortie' }).click();
    const dialog = page.getByRole('dialog', { name: /Progression — Coupe/ });
    await dialog.getByRole('button', { name: 'Ajouter une règle' }).click();
    await dialog.getByRole('checkbox', { name: 'Suisse' }).click();
    await dialog.getByRole('radio', { name: 'Place' }).click();
    const map = dialog.getByRole('list', {
      name: 'Associer chaque match à une place',
    });
    await map.getByRole('combobox').click();
    await page.getByRole('option', { name: 'S3 · Exempt' }).click();
    await dialog.getByRole('button', { name: 'Enregistrer' }).click();
    await expect(dialog).toBeHidden();

    await phaseSelect(page, 'Suisse').click();
    const slot = page.locator('[data-slot-key="S3"]');
    await expect(slot).toBeVisible();
    await expect(slot).not.toHaveClass(/schematic-slot--interactive/);
    await expect(slot).toContainText(/Vainqueur/);
  });
});
