import { expect, test } from '@playwright/test';

import {
  createIsolatedCompetition,
  getPrimaryStageId,
  playUpApiBase,
  readStructureStageHub,
} from './hostSeed';
import { selectConfrontationTile } from './cup-tree-e2e-ui';

test.describe('Coupe sans arbre — modifier la structure (Host + PostgreSQL)', () => {
  test('pré-remplit 4 confrontations / 1 tour puis reconstruit en arbre 1 tour', async ({
    page,
    request,
  }) => {
    const competitionId = await createIsolatedCompetition(
      request,
      'Cup edit structure E2E',
    );

    const structureCreate = await request.post(
      `${playUpApiBase()}/competitions/${competitionId}/structure`,
      { data: { format: 'Cup', bracketSize: 8 } },
    );
    expect(structureCreate.ok()).toBeTruthy();

    const stageId = await getPrimaryStageId(request, competitionId);
    const hubBefore = await readStructureStageHub(
      request,
      competitionId,
      stageId,
    );
    expect(hubBefore.cupShape).toBeFalsy();
    expect(hubBefore.formatKind).toBe('Cup');
    expect(hubBefore.status).toBe('Draft');

    await page.goto(`/competitions/${competitionId}/structure`);
    await page.getByRole('button', { name: 'Modifier la structure' }).click();

    const dialog = page.getByRole('dialog', {
      name: /Modifier la structure/i,
    });
    await expect(dialog).toBeVisible();

    const confrontationGroup = dialog.getByRole('radiogroup', {
      name: 'Nombre de confrontations',
    });
    await expect(
      confrontationGroup.getByRole('radio', { name: /4 · 8 équipes/ }),
    ).toBeChecked();

    const roundGroup = dialog.getByRole('radiogroup', {
      name: 'Nombre de tours',
    });
    await expect(
      roundGroup.getByRole('radio', { name: '1', exact: true }),
    ).toBeChecked();

    const rebuild = dialog.getByRole('button', { name: 'Reconstruire' });
    await expect(rebuild).toBeDisabled();

    await selectConfrontationTile(page, 2);
    await expect(rebuild).toBeEnabled();
    await rebuild.click();
    await expect(dialog).toBeHidden();

    const hubAfter = await readStructureStageHub(
      request,
      competitionId,
      stageId,
    );
    expect(hubAfter.matchCount).toBe(0);
    expect(hubAfter.cupShape).toMatchObject({
      firstRoundConfrontations: 2,
      roundCount: 1,
      thirdPlace: false,
    });
  });
});
