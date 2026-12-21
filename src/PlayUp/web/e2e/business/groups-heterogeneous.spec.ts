import { expect, test } from '@playwright/test';
import {
  ensureHeterogeneousGroupsHostFixture,
  playUpApiBase,
} from './hostSeed';

/**
 * Host + PostgreSQL E2E — heterogeneous Groups [3, 5]:
 * schematic seats, manual placement, draw, materialize, AcrossGroups warning.
 */
test.describe('Play’Up business (Host + PostgreSQL)', () => {
  test.describe.configure({ mode: 'serial' });

  test('heterogeneous groups — schematic, placement, draw, materialize, qualification', async ({
    page,
    request,
  }) => {
    test.setTimeout(180_000);
    const fixture = await ensureHeterogeneousGroupsHostFixture(request);
    await page.goto(
      `/competitions/${fixture.competitionId}/structure?stage=${fixture.stageId}`,
    );

    await expect(page.getByRole('group', { name: '2 groupes' })).toBeVisible();
    await expect(page.getByText('0/3')).toBeVisible();
    await expect(page.getByText('0/5')).toBeVisible();
    await expect(page.getByText(/En trop/)).toHaveCount(0);

    const edit = page.getByRole('button', { name: /Modifier la structure/i });
    await expect(edit).toBeVisible();
    await edit.click();
    const editDialog = page.getByRole('dialog', {
      name: /Modifier la structure/,
    });
    await expect(editDialog).toBeVisible();
    const customize = editDialog.getByRole('switch', {
      name: 'Personnaliser la répartition',
    });
    await expect(customize).toBeVisible();
    await expect(customize).toBeChecked();
    await editDialog.getByRole('button', { name: 'Annuler' }).click();

    const drawRules = await request.put(
      `${playUpApiBase()}/stages/${fixture.stageId}/draw-rules`,
      { data: { clear: false, mode: 'Random', numberOfPots: 5 } },
    );
    expect(drawRules.ok()).toBeTruthy();
    await page.reload();
    const drawCta = page.getByRole('button', {
      name: 'Lancer le tirage',
      exact: true,
    });
    await expect(drawCta).toBeVisible();
    await drawCta.click();
    const drawDialog = page.getByRole('dialog', {
      name: /Exécutions de tirage/,
    });
    await expect(drawDialog).toBeVisible();
    await drawDialog
      .getByRole('button', { name: 'Lancer le tirage', exact: true })
      .click();
    await expect(drawDialog.getByText(/Groupe A/)).toBeVisible();
    await expect(drawDialog.getByText(/Groupe B/)).toBeVisible();
    await drawDialog.getByRole('button', { name: 'Fermer' }).click();

    const overview = await request.get(
      `${playUpApiBase()}/stages/${fixture.stageId}`,
    );
    expect(overview.ok()).toBeTruthy();
    const stage = (await overview.json()) as {
      draws?: { id: string; status: string }[];
      groups?: { id: string; entryIds: string[] }[];
    };
    for (const draw of stage.draws ?? []) {
      if (draw.status !== 'Cancelled') {
        const cancelled = await request.post(
          `${playUpApiBase()}/stages/${fixture.stageId}/draws/${draw.id}/cancel`,
        );
        expect(cancelled.ok()).toBeTruthy();
      }
    }
    const afterCancel = await request.get(
      `${playUpApiBase()}/stages/${fixture.stageId}`,
    );
    const afterCancelBody = (await afterCancel.json()) as {
      groups?: { id: string; entryIds: string[] }[];
    };
    for (const group of afterCancelBody.groups ?? []) {
      if (group.entryIds.length === 0) continue;
      const cleared = await request.put(
        `${playUpApiBase()}/stages/${fixture.stageId}/groups/${group.id}/membership`,
        { data: { entryIds: [], expectedEntryIds: group.entryIds } },
      );
      expect(cleared.ok()).toBeTruthy();
    }
    await page.reload();
    await expect(page.getByText('0/3')).toBeVisible();
    await expect(page.getByText('0/5')).toBeVisible();

    const placeCta = page.getByRole('button', { name: 'Placer manuellement' });
    await expect(placeCta).toBeVisible();
    await placeCta.click();
    const groupA = page.getByRole('menuitem', {
      name: /Groupe A, 0 équipes sur 3/,
    });
    await expect(groupA).toBeVisible();
    await groupA.click();
    const placement = page.getByRole('dialog', { name: /Placement/ });
    await expect(placement).toBeVisible();
    await expect(
      placement.getByText('3', { exact: true }).first(),
    ).toBeVisible();
    const teams = placement.locator(
      'button[role="checkbox"][aria-checked="false"]:not([aria-disabled="true"])',
    );
    await expect(teams.first()).toBeVisible();
    expect(await teams.count()).toBeGreaterThanOrEqual(3);
    for (let i = 0; i < 3; i += 1) {
      await teams.first().click();
    }
    await placement.getByRole('button', { name: 'Enregistrer' }).click();
    await expect(page.getByText('3/3')).toBeVisible();

    await placeCta.click();
    const groupB = page.getByRole('menuitem', {
      name: /Groupe B, 0 équipes sur 5/,
    });
    await expect(groupB).toBeVisible();
    await groupB.click();
    const placementB = page.getByRole('dialog', { name: /Placement/ });
    await expect(placementB).toBeVisible();
    const remaining = placementB.locator(
      'button[role="checkbox"][aria-checked="false"]:not([aria-disabled="true"])',
    );
    await expect(remaining.first()).toBeVisible();
    expect(await remaining.count()).toBeGreaterThanOrEqual(5);
    for (let i = 0; i < 5; i += 1) {
      await remaining.first().click();
    }
    await placementB.getByRole('button', { name: 'Enregistrer' }).click();
    await expect(page.getByText('5/5')).toBeVisible();

    await page.getByRole('button', { name: 'Ajouter une sortie' }).click();
    const qual = page.getByRole('dialog', { name: /Qualifications/ });
    await expect(qual).toBeVisible();
    await qual
      .getByRole('button', { name: 'Ajouter une qualification' })
      .click();
    await qual
      .getByRole('radio', { name: /Classement entre les groupes/ })
      .or(qual.getByRole('checkbox', { name: /Classement entre les groupes/ }))
      .click();
    await expect(
      qual.getByText(
        /Les groupes n’ont pas tous la même taille, donc ils ne jouent pas le même nombre de matchs/,
      ),
    ).toBeVisible();
    await qual.getByRole('button', { name: 'Fermer' }).click();

    const stagePrepare = await request.post(
      `${playUpApiBase()}/stages/${fixture.stageId}/prepare`,
    );
    expect(stagePrepare.ok()).toBeTruthy();
    const prepare = await request.post(
      `${playUpApiBase()}/competitions/${fixture.competitionId}/prepare`,
    );
    expect(prepare.ok()).toBeTruthy();
    const materialize = await request.post(
      `${playUpApiBase()}/stages/${fixture.stageId}/matches/materialize`,
    );
    expect(materialize.ok()).toBeTruthy();
    await page.reload();
    const matches = page.getByRole('region', { name: 'Matchs' });
    await expect(
      matches.getByText('Tous les matchs prévus sont créés.'),
    ).toBeVisible();
  });
});
