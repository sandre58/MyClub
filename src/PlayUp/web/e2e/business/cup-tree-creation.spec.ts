import { expect, test } from '@playwright/test';

import {
  createIsolatedCompetition,
  getPrimaryStageId,
  playUpApiBase,
  readCupTreeStructureStage,
  replaceCompetitionRegulation,
} from './hostSeed';
import {
  expectCupMiniSchematicInDialog,
  openAddPhaseDialog,
  selectConfrontationTile,
  selectCustomConfrontations,
  selectRoundCountTile,
  submitAddPhaseDialog,
} from './cup-tree-e2e-ui';

test.describe('Coupe multi-tours — création (Host + PostgreSQL)', () => {
  test.describe.configure({ mode: 'serial' });

  test('Crée une phase 16 équipes / 4 tours avec mini-schéma', async ({
    page,
    request,
  }) => {
    const competitionId = await createIsolatedCompetition(request);
    await page.goto(`/competitions/${competitionId}/structure`);

    await openAddPhaseDialog(page, 'Tableau principal');
    await selectConfrontationTile(page, 8);
    await expectCupMiniSchematicInDialog(page);
    await expect(
      page.getByRole('dialog').getByText('Finale', { exact: true }),
    ).toBeVisible();
    await submitAddPhaseDialog(page);

    await expect(page.getByText('Tableau principal').first()).toBeVisible();

    const stageId = await getPrimaryStageId(request, competitionId);
    const structure = await readCupTreeStructureStage(
      request,
      competitionId,
      stageId,
    );
    expect(structure.cupShape).toMatchObject({
      firstRoundConfrontations: 8,
      roundCount: 4,
      thirdPlace: false,
    });
  });

  test('Personnalisé 12 réduit les tours (12 → 6 → 3) et grise la petite finale', async ({
    page,
    request,
  }) => {
    const competitionId = await createIsolatedCompetition(request);
    await page.goto(`/competitions/${competitionId}/structure`);

    await openAddPhaseDialog(page, 'Douze équipes');
    await selectCustomConfrontations(page, 12);
    await expectCupMiniSchematicInDialog(page);
    await expect(page.getByRole('dialog').getByText('Tour 1')).toBeVisible();
    await expect(page.getByRole('dialog').getByText('Tour 3')).toBeVisible();
    await selectRoundCountTile(page, 3);
    const thirdPlace = page
      .getByRole('dialog')
      .getByRole('switch', { name: 'Petite finale' });
    await expect(thirdPlace).toBeDisabled();
    await expect(thirdPlace).not.toBeChecked();
    await submitAddPhaseDialog(page);
    await expect(page.getByText('Douze équipes')).toBeVisible();

    const stageId = await getPrimaryStageId(request, competitionId);
    const structure = await readCupTreeStructureStage(
      request,
      competitionId,
      stageId,
    );
    expect(structure.cupShape).toMatchObject({
      firstRoundConfrontations: 12,
      roundCount: 3,
      thirdPlace: false,
    });
  });

  test('Refuse le plafond d’équipes (409 API + tuile désactivée)', async ({
    page,
    request,
  }) => {
    const competitionId = await createIsolatedCompetition(request);
    await replaceCompetitionRegulation(request, competitionId, {
      maximumTeams: 16,
    });

    const configure = await request.post(
      `${playUpApiBase()}/competitions/${competitionId}/structure`,
      {
        data: {
          format: 'Cup',
          stageName: 'Trop grand',
          firstRoundConfrontations: 16,
          roundCount: 1,
          thirdPlace: false,
        },
      },
    );
    expect(configure.status()).toBe(409);
    const problem = (await configure.json()) as { code?: string };
    expect(problem.code).toBe('Rules.EntryRulesInvalid');

    await page.goto(`/competitions/${competitionId}/structure`);
    await openAddPhaseDialog(page, 'Cap');

    const tile16 = page.getByRole('dialog').getByRole('radio', {
      name: /32 · 16 confrontations/,
    });
    await expect(tile16).toBeDisabled();
    await expect(page.getByRole('dialog')).toContainText('Max. 16 équipes');

    const submit = page.getByRole('dialog').getByRole('button', {
      name: 'Créer la phase',
    });
    await selectConfrontationTile(page, 8);
    await expect(submit).toBeEnabled();
    await page
      .getByRole('dialog')
      .getByRole('button', { name: 'Annuler' })
      .click();
  });
});
