import { expect, test } from '@playwright/test';

import {
  ensureSwiss8x3ReadyForNextRoundGeneration,
  getSwissPrimaryStageFromStructure,
} from './hostSeed';

/**
 * Host + PostgreSQL E2E — Swiss next-round preview (PR2 UI).
 * One-time DevRunner seed: `swiss-8x3:running` (brief) or `swiss-8x3:prepared`.
 * Each run finishes open matches / dematerializes last round via API when needed
 * (no `--reset`, same approach as groups-materialize).
 * Not seeded in `.github/workflows/ci.yml` — local only until Stéphane decides.
 */
test.describe('Play’Up business — Swiss next round (Host + PostgreSQL)', () => {
  test.describe.configure({ mode: 'serial' });

  test('Structure — preview then create round updates generated count', async ({
    page,
    request,
  }) => {
    const { competitionId, stageId, generatedBefore } =
      await ensureSwiss8x3ReadyForNextRoundGeneration(request);

    await page.goto(
      `/competitions/${competitionId}/structure?stage=${encodeURIComponent(stageId)}`,
    );

    const matches = page.getByRole('region', { name: 'Matchs' });
    await matches
      .getByRole('button', { name: /Générer le tour|Generate Swiss round/i })
      .click();

    const dialog = page.getByRole('dialog');
    await expect(dialog).toBeVisible();
    await expect(
      dialog.locator('.structure-swiss-preview-dialog__pair').first(),
    ).toBeVisible();
    await dialog
      .getByRole('button', { name: /Créer le tour|Create round/i })
      .click();

    await expect(dialog).toBeHidden();

    const after = await getSwissPrimaryStageFromStructure(
      request,
      competitionId,
    );
    const generatedAfter =
      after.swissGenerateNextRound?.generatedRoundCount ?? -1;
    if (generatedAfter <= generatedBefore) {
      throw new Error(
        `Expected generated round count to increase (${generatedBefore} → ${generatedAfter}).`,
      );
    }

    const progressPattern = new RegExp(
      `${generatedAfter}\\s*/\\s*${after.swissGenerateNextRound?.plannedRoundCount ?? 3}`,
    );
    await expect(matches.getByText(progressPattern)).toBeVisible();
  });
});
