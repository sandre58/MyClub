import { expect, test } from '@playwright/test';

import { expectCupSlotsTextVisible } from './cupSlotTextFit';
import {
  addPeerCupTreeStage,
  configureCompetitionCupTree,
  createIsolatedCompetition,
  readStageOverview,
  readStageSchematic,
  readStructureStageHub,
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
    await scrollSchematicToEnd(page);
    await expectCupSlotsTextVisible(page);

    const overview = await readStageOverview(request, shell.stageId);
    const terminalPairKeys = overview.bracketPairs
      .map((pair) => pair.pairKey)
      .filter((pairKey) => pairKey.startsWith('T3-'))
      .sort();
    expect(terminalPairKeys).toEqual(['T3-P1', 'T3-P2', 'T3-P3']);

    const hub = await readStructureStageHub(
      request,
      competitionId,
      shell.stageId,
    );
    expect(hub.progressionPathCount).toBe(3);
    expect(
      hub.progressionIntents?.some((intent) => intent.outcome === 'Winner'),
    ).toBe(true);

    const schematic = await readStageSchematic(request, shell.stageId);
    for (const pairKey of terminalPairKeys) {
      const winnerFeedsIntoPair = (schematic.feedWires ?? []).filter(
        (wire) => wire.outcome === 'Winner' && wire.targetPairKey === pairKey,
      );
      expect(winnerFeedsIntoPair.length).toBeGreaterThan(0);
      expect(
        new Set(winnerFeedsIntoPair.map((wire) => wire.sourcePairKey)).size,
      ).toBeGreaterThan(0);
    }
    const winnerWiresIntoFinalRound = (schematic.feedWires ?? []).filter(
      (wire) =>
        wire.outcome === 'Winner' &&
        terminalPairKeys.includes(wire.targetPairKey),
    );
    expect(
      new Set(winnerWiresIntoFinalRound.map((wire) => wire.targetPairKey)).size,
    ).toBe(3);
    expect(
      new Set(winnerWiresIntoFinalRound.map((wire) => wire.sourcePairKey)).size,
    ).toBeGreaterThanOrEqual(3);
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
