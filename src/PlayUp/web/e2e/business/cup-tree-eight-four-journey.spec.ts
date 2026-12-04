import { expect, test } from '@playwright/test';

import { expectCupSlotsTextVisible } from './cupSlotTextFit';
import {
  configureCompetitionCupTree,
  createIsolatedCompetition,
  fillCupTreeEntryRoundSlots,
  finishScheduledMatchViaApi,
  findFixtureMatchIds,
  materializeCupPairs,
  openSportiveExploitation,
  playUpApiBase,
  readStageOverview,
} from './hostSeed';
import {
  applyProgressionFromOverview,
  clickCreateMatchesInMatchesTile,
  expectSchematicCupRounds,
  overrideRoundSingleLeg,
  scrollSchematicToEnd,
  setStageDefaultTwoLegs,
} from './cup-tree-e2e-ui';

test.describe('Coupe multi-tours — parcours 8 × 4 (Host + PostgreSQL)', () => {
  test.describe.configure({ mode: 'serial' });

  const shape = {
    firstRoundConfrontations: 8,
    roundCount: 4,
    thirdPlace: true,
  } as const;

  let competitionId = '';
  let stageId = '';

  test.beforeAll(async ({ request }) => {
    competitionId = await createIsolatedCompetition(request, 'E2E 8×4 PF');
    const shell = await configureCompetitionCupTree(
      request,
      competitionId,
      shape,
      'Phase finale',
    );
    stageId = shell.stageId;
    await fillCupTreeEntryRoundSlots(request, competitionId, stageId, 8);
  });

  test('Format 2 manches puis finale à 1 manche (tuile Format de confrontation)', async ({
    page,
    request,
  }) => {
    const formatCompetitionId = await createIsolatedCompetition(
      request,
      'E2E 8×4 Format',
    );
    const formatShell = await configureCompetitionCupTree(
      request,
      formatCompetitionId,
      shape,
      'Phase finale',
    );
    await page.goto(
      `/competitions/${formatCompetitionId}/structure?stage=${formatShell.stageId}`,
    );
    await setStageDefaultTwoLegs(page);
    await overrideRoundSingleLeg(page, 'Tour 4');
    const panel = page.locator('#tile-confrontation');
    await expect(panel).toContainText('Aller-retour');
    await expect(panel).toContainText('Tour 4');
    await expect(panel).toContainText('Match unique');
  });

  test('Prépare et démarre avec le tour 1 rempli (tours suivants vides)', async ({
    page,
    request,
  }) => {
    const startCompetitionId = await createIsolatedCompetition(
      request,
      'E2E 8×4 Start',
    );
    const startShell = await configureCompetitionCupTree(
      request,
      startCompetitionId,
      shape,
      'Phase finale',
    );
    await fillCupTreeEntryRoundSlots(
      request,
      startCompetitionId,
      startShell.stageId,
      8,
    );
    await sendPrepare(request, startCompetitionId, startShell.stageId);

    await page.goto(
      `/competitions/${startCompetitionId}/structure?stage=${startShell.stageId}`,
    );
    await clickCreateMatchesInMatchesTile(page);
    const startPhase = page.getByRole('button', { name: /Démarrer la phase/i });
    await expect(startPhase).toBeVisible();
    await startPhase.click();
    const competitionStart = await request.post(
      `${playUpApiBase()}/competitions/${startCompetitionId}/start`,
    );
    expect(competitionStart.ok()).toBeTruthy();
    await page.goto(`/competitions/${startCompetitionId}`);
    await expect(page.getByText('Phase finale')).toBeVisible();
  });

  test('Matérialise tour par tour et expose la petite finale sur le schéma', async ({
    page,
    request,
  }) => {
    await sendPrepare(request, competitionId, stageId);

    await page.goto(
      `/competitions/${competitionId}/structure?stage=${stageId}`,
    );
    await expectSchematicCupRounds(page, 4);
    await expect(
      page.locator('.schematic-cup').getByText('Petite finale'),
    ).toBeVisible();
    await scrollSchematicToEnd(page);
    await expectCupSlotsTextVisible(page);

    await clickCreateMatchesInMatchesTile(page);
    expect(
      (await findFixtureMatchIds(request, stageId, 'P1')).length,
    ).toBeGreaterThan(0);

    await page.goto(
      `/competitions/${competitionId}/structure?stage=${stageId}`,
    );
    await clickCreateMatchesInMatchesTile(page);
    expect(
      (await findFixtureMatchIds(request, stageId, 'T2-P1')).length,
    ).toBeGreaterThan(0);

    await materializeCupPairs(request, stageId, ['T3-P1', 'T3-P2']);
    await materializeCupPairs(request, stageId, ['PF-P1']);

    const pfMatches = await findFixtureMatchIds(request, stageId, 'PF-P1');
    expect(pfMatches.length).toBeGreaterThan(0);
    await page.goto(
      `/competitions/${competitionId}/structure?stage=${stageId}`,
    );
    await scrollSchematicToEnd(page);
    await expect(
      page.locator('.schematic-cup').getByText('Petite finale'),
    ).toBeVisible();
  });

  test('Applique la progression depuis la vue d’ensemble (idempotent)', async ({
    page,
    request,
  }) => {
    const progressionCompetitionId = await createIsolatedCompetition(
      request,
      'E2E 8×4 Prog',
    );
    const progressionShell = await configureCompetitionCupTree(
      request,
      progressionCompetitionId,
      shape,
      'Phase finale',
    );
    await fillCupTreeEntryRoundSlots(
      request,
      progressionCompetitionId,
      progressionShell.stageId,
      8,
    );
    await sendPrepare(
      request,
      progressionCompetitionId,
      progressionShell.stageId,
    );
    await materializeCupPairs(request, progressionShell.stageId, null);
    await openSportiveExploitation(
      request,
      progressionCompetitionId,
      progressionShell.stageId,
    );

    const matchIds = await findFixtureMatchIds(
      request,
      progressionShell.stageId,
      'P1',
    );
    await finishScheduledMatchViaApi(request, matchIds[0]!, 2, 1);

    await page.goto(`/competitions/${progressionCompetitionId}`);
    await applyProgressionFromOverview(page);
    const winnerOnStructure = await readStageOverview(
      request,
      progressionShell.stageId,
    );
    const downstream = winnerOnStructure.slots.find((slot) =>
      slot.slotKey.startsWith('T2-S'),
    );
    expect(downstream?.displayName).toBeTruthy();

    await page.reload();
    await expect(
      page.getByRole('link', { name: /Progression en attente/i }),
    ).toBeHidden();
    await expect(
      page.getByRole('button', { name: 'Appliquer la progression' }),
    ).toHaveCount(0);
  });
});

async function sendPrepare(
  request: import('@playwright/test').APIRequestContext,
  competitionId: string,
  stageId: string,
): Promise<void> {
  const stage = await request.post(
    `${playUpApiBase()}/stages/${stageId}/prepare`,
  );
  expect(stage.ok()).toBeTruthy();
  const competition = await request.post(
    `${playUpApiBase()}/competitions/${competitionId}/prepare`,
  );
  expect(competition.ok()).toBeTruthy();
}
