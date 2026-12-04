import { expect, test, devices } from '@playwright/test';

import { expectCupSlotsTextVisible } from './cupSlotTextFit';
import {
  configureCompetitionCupTree,
  createIsolatedCompetition,
} from './hostSeed';
import {
  expectSchematicCupRounds,
  scrollSchematicToEnd,
} from './cup-tree-e2e-ui';

test.use({ ...devices['Pixel 7'] });

/**
 * Host + PostgreSQL — schématiques coupe (viewport Pixel 7).
 */
test.describe('Coupe multi-tours — schémas Pixel 7 (Host + PostgreSQL)', () => {
  test('Schéma 1 tour lisible sur Pixel 7', async ({ page, request }) => {
    const competitionId = await createIsolatedCompetition(request, 'PX7 mono');
    const shell = await configureCompetitionCupTree(
      request,
      competitionId,
      { firstRoundConfrontations: 4, roundCount: 1, thirdPlace: false },
      'Mono',
    );
    await page.goto(
      `/competitions/${competitionId}/structure?stage=${shell.stageId}`,
    );
    await expectSchematicCupRounds(page, 1);
    await scrollSchematicToEnd(page);
    await expectCupSlotsTextVisible(page);
  });

  test('Schéma multi-tours 8 × 4 lisible sur Pixel 7', async ({
    page,
    request,
  }) => {
    const competitionId = await createIsolatedCompetition(request, 'PX7 multi');
    const shell = await configureCompetitionCupTree(
      request,
      competitionId,
      { firstRoundConfrontations: 8, roundCount: 4, thirdPlace: true },
      'Multi',
    );
    await page.goto(
      `/competitions/${competitionId}/structure?stage=${shell.stageId}`,
    );
    await expectSchematicCupRounds(page, 4);
    await scrollSchematicToEnd(page);
    await expectCupSlotsTextVisible(page);
    await expect(
      page.locator('.schematic-cup').getByText('Petite finale'),
    ).toBeVisible();
  });
});
