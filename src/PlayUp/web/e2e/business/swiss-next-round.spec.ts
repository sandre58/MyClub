import { execSync } from 'node:child_process';
import { expect, test } from '@playwright/test';

import {
  findSwiss8x3Competition,
  getSwissPrimaryStageFromStructure,
} from './hostSeed';

const REPO_ROOT = '/agent/repos/myclub';

/**
 * Host + PostgreSQL E2E — Swiss next-round preview (PR2 UI).
 * Requires local DevRunner seed: `swiss-8x3:prepared` (0 tours générés, prêt pour le tour 1).
 * This scenario is not listed in `.github/workflows/ci.yml` Host E2E seeds — run locally.
 */
test.describe('Play’Up business — Swiss next round (Host + PostgreSQL)', () => {
  test.beforeEach(async ({ request }) => {
    execSync(
      'dotnet run --project src/PlayUp/MyClub.PlayUp.DevRunner -- --reset --scenarios swiss-8x3:prepared',
      {
        cwd: REPO_ROOT,
        env: {
          ...process.env,
          PATH: `${process.env.HOME}/.dotnet:${process.env.PATH}`,
        },
        stdio: 'pipe',
      },
    );
    for (let attempt = 0; attempt < 20; attempt += 1) {
      const ready = await request.get('http://127.0.0.1:5287/health/ready');
      if (ready.ok()) {
        return;
      }
      await new Promise((resolve) => setTimeout(resolve, 500));
    }
    throw new Error('Host not ready after Swiss seed reset.');
  });

  test('Structure — preview then create round updates generated count', async ({
    page,
    request,
  }) => {
    const competition = await findSwiss8x3Competition(request);
    const before = await getSwissPrimaryStageFromStructure(
      request,
      competition.id,
    );
    const readiness = before.swissGenerateNextRound;
    if (!readiness?.ready) {
      throw new Error(
        `Expected swissGenerateNextRound.ready before UI test (seed swiss-8x3:prepared). Blockers: ${readiness?.blockerCodes?.join(', ') ?? 'none'}`,
      );
    }

    const generatedBefore = readiness.generatedRoundCount;

    await page.goto(
      `/competitions/${competition.id}/structure?stage=${encodeURIComponent(before.stageId)}`,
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
    await expect(
      matches.getByText(/1 \/ 3 tours générés|1 \/ 3 rounds generated/),
    ).toBeVisible();

    const after = await getSwissPrimaryStageFromStructure(
      request,
      competition.id,
    );
    const generatedAfter =
      after.swissGenerateNextRound?.generatedRoundCount ?? -1;
    if (generatedAfter <= generatedBefore) {
      throw new Error(
        `Expected generated round count to increase (${generatedBefore} → ${generatedAfter}).`,
      );
    }
  });
});
