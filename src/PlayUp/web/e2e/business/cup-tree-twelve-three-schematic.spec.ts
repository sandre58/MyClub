import { expect, test } from '@playwright/test';

import { expectCupSlotsTextVisible } from './cupSlotTextFit';
import {
  addPeerCupTreeStage,
  configureCompetitionCupTree,
  createIsolatedCompetition,
  playUpApiBase,
  wireTerminalWinnerSortiesToPeer,
} from './hostSeed';
import {
  expectSchematicCupRounds,
  openAddPhaseDialog,
  scrollSchematicToEnd,
  selectConfrontationTile,
  selectRoundCountTile,
  submitAddPhaseDialog,
} from './cup-tree-e2e-ui';

test.describe('Coupe multi-tours — schémas 12×3 et 1 tour (Host + PostgreSQL)', () => {
  test.describe.configure({ mode: 'serial' });

  test('12 → 6 → 3 projette trois colonnes et trois fils Winner intra-arbre', async ({
    page,
    request,
  }) => {
    const competitionId = await createIsolatedCompetition(request, 'E2E 12×3');
    const shell = await configureCompetitionCupTree(
      request,
      competitionId,
      { firstRoundConfrontations: 12, roundCount: 3, thirdPlace: false },
      'Phase 12',
    );
    const peerId = await addPeerCupTreeStage(
      request,
      competitionId,
      { firstRoundConfrontations: 2, roundCount: 1, thirdPlace: false },
      'Aval',
    );
    await wireTerminalWinnerSortiesToPeer(request, shell.stageId, peerId, []);

    await page.goto(
      `/competitions/${competitionId}/structure?stage=${shell.stageId}`,
    );
    await expectSchematicCupRounds(page, 3);
    await expect(page.locator('.schematic-cup--multi')).toBeVisible();
    await expect(page.locator('.schematic-cup__feed-wire')).not.toHaveCount(0);
    await scrollSchematicToEnd(page);
    await expectCupSlotsTextVisible(page);

    const structure = await request.get(
      `${playUpApiBase()}/competitions/${competitionId}/structure`,
    );
    const view = (await structure.json()) as {
      stages: {
        stageId: string;
        progressionIntents?: { outcome: string; roundId: string }[] | null;
        progressionPathCount?: number;
      }[];
    };
    const hub = view.stages.find((row) => row.stageId === shell.stageId);
    expect(hub?.progressionIntents).toEqual(
      expect.arrayContaining([expect.objectContaining({ outcome: 'Winner' })]),
    );
    expect(hub?.progressionPathCount).toBe(3);
  });

  test('Coupe à 1 tour (forme enregistrée) affiche une colonne de confrontations', async ({
    page,
    request,
  }) => {
    const competitionId = await createIsolatedCompetition(
      request,
      'E2E 1 tour',
    );
    await page.goto(`/competitions/${competitionId}/structure`);
    await openAddPhaseDialog(page, 'Barrage');
    await selectConfrontationTile(page, 4);
    await selectRoundCountTile(page, 1);
    await submitAddPhaseDialog(page);

    await expectSchematicCupRounds(page, 1);
    await expect(page.locator('.schematic-cup__round')).toHaveCount(1);
    await expect(
      page.locator('.schematic-cup__wire-line').first(),
    ).toBeVisible();
  });
});
