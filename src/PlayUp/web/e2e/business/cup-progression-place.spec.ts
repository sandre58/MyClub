import { expect, test } from '@playwright/test';
import {
  addPeerCupTreeStage,
  configureCompetitionCupTree,
  createIsolatedCompetition,
  readStructureStageHub,
} from './hostSeed';

test.describe('Play’Up business (Host + PostgreSQL) — cup progression', () => {
  test('Place mapping from the final asks for one place and saves', async ({
    page,
    request,
  }) => {
    const competitionId = await createIsolatedCompetition(
      request,
      'E2E Progression finale',
    );
    const { stageId } = await configureCompetitionCupTree(
      request,
      competitionId,
      { firstRoundConfrontations: 4, roundCount: 3, thirdPlace: false },
    );
    await addPeerCupTreeStage(
      request,
      competitionId,
      { firstRoundConfrontations: 2, roundCount: 2, thirdPlace: false },
      'Aval',
    );
    await page.goto(`/competitions/${competitionId}/structure`);

    await page
      .locator('button.structure-topology__select')
      .filter({ hasText: 'Tableau' })
      .click();
    await page.getByRole('button', { name: 'Ajouter une sortie' }).click();
    const dialog = page.getByRole('dialog', { name: /Progression — Tableau/ });
    await dialog.getByRole('button', { name: 'Ajouter une règle' }).click();
    await dialog.getByRole('radio', { name: 'Aval' }).click();
    await dialog.getByRole('radio', { name: 'Place' }).click();
    const map = dialog.getByRole('list', {
      name: 'Associer chaque match à une place',
    });
    await expect(map.getByRole('combobox')).toHaveCount(1);
    await map.getByRole('combobox').click();
    await page.getByRole('option').first().click();
    await dialog.getByRole('button', { name: 'Enregistrer' }).click();
    await expect(dialog).toBeHidden();

    const hub = await readStructureStageHub(request, competitionId, stageId);
    expect(hub.progressionPathCount).toBe(1);
    expect(hub.progressionIntents?.[0]?.expandedPathCount).toBe(1);
  });
});
