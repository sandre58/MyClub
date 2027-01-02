import { expect, test } from '@playwright/test';
import {
  createIsolatedCompetition,
  playUpApiBase,
  runCupSlotDrawPublishAndApply,
  seedCupTreeTeams,
} from './hostSeed';

type StageOverview = {
  name: string;
  slots: {
    slotKey: string;
    entryId?: string | null;
    displayName?: string | null;
  }[];
  manualEntriesAddAllowed?: boolean;
};

async function apiOk(
  request: Parameters<Parameters<typeof test>[1]>[0]['request'],
  method: 'GET' | 'PUT' | 'POST' | 'DELETE',
  path: string,
  body?: unknown,
): Promise<void> {
  const response = await request.fetch(`${playUpApiBase()}${path}`, {
    method,
    data: body,
  });
  if (!response.ok()) {
    throw new Error(
      `${method} ${path} failed (${response.status()}): ${await response.text()}`,
    );
  }
}

async function readOverview(
  request: Parameters<Parameters<typeof test>[1]>[0]['request'],
  stageId: string,
): Promise<StageOverview> {
  const response = await request.get(`${playUpApiBase()}/stages/${stageId}`);
  if (!response.ok()) {
    throw new Error(
      `GET /api/stages/${stageId} failed (${response.status()}): ${await response.text()}`,
    );
  }
  return (await response.json()) as StageOverview;
}

/**
 * After a drawn team is deleted, the organizer adds a replacement on the
 * structure page and places it in the freed slot.
 */
test.describe('Play’Up business (Host + PostgreSQL)', () => {
  test('Cup — replace a deleted drawn team from the structure page', async ({
    page,
    request,
  }) => {
    const competitionId = await createIsolatedCompetition(
      request,
      'Cup freed drawn slot',
    );
    const entryIds = await seedCupTreeTeams(request, competitionId, 5);

    const structureCreate = await request.post(
      `${playUpApiBase()}/competitions/${competitionId}/structure`,
      { data: { format: 'Cup', bracketSize: 4 } },
    );
    if (!structureCreate.ok()) {
      throw new Error(
        `POST structure failed (${structureCreate.status()}): ${await structureCreate.text()}`,
      );
    }
    const configured = (await structureCreate.json()) as {
      structure: { format: { primaryStageId?: string | null } };
    };
    const stageId = configured.structure.format.primaryStageId?.trim();
    if (!stageId) {
      throw new Error(`No primary stage for competition ${competitionId}`);
    }

    await apiOk(request, 'PUT', `/stages/${stageId}/manual-entries`, {
      entryIds: entryIds.slice(0, 4),
      expectedEntryIds: [],
    });
    await apiOk(request, 'PUT', `/stages/${stageId}/draw-rules`, {
      clear: false,
      mode: 'Random',
    });
    await runCupSlotDrawPublishAndApply(request, stageId);

    const drawn = await readOverview(request, stageId);
    const deletedSlot = drawn.slots.find((slot) => slot.slotKey === 'S1');
    const deletedId = deletedSlot?.entryId;
    const deletedName = deletedSlot?.displayName;
    if (!deletedId || !deletedName) {
      throw new Error('Expected a drawn occupant on S1.');
    }

    await page.goto(`/competitions/${competitionId}/teams`);
    await page
      .getByRole('button', { name: `Supprimer ${deletedName}` })
      .click();
    const confirm = page.getByRole('dialog', {
      name: `Supprimer « ${deletedName} » ?`,
    });
    await confirm
      .getByRole('button', { name: 'Supprimer', exact: true })
      .click();
    await expect(
      page.getByRole('button', { name: `Supprimer ${deletedName}` }),
    ).toHaveCount(0);

    const afterDelete = await readOverview(request, stageId);
    expect(afterDelete.manualEntriesAddAllowed).toBe(true);
    expect(
      afterDelete.slots.find((slot) => slot.slotKey === 'S1')?.entryId ?? null,
    ).toBeNull();

    await page.goto(
      `/competitions/${competitionId}/structure?stage=${stageId}`,
    );
    await expect(
      page.getByRole('heading', { name: 'Structure' }),
    ).toBeVisible();
    await page
      .getByRole('button', { name: 'Modifier les équipes', exact: true })
      .click();
    const composition = page.getByRole('dialog', {
      name: /Équipes — Coupe/,
    });
    await expect(composition).toBeVisible();
    const remainingDrawn = afterDelete.slots.find(
      (slot) => slot.entryId && slot.displayName,
    );
    if (!remainingDrawn?.displayName) {
      throw new Error('Expected a remaining drawn team.');
    }
    const locked = composition.getByRole('checkbox', {
      name: remainingDrawn.displayName,
    });
    await expect(locked).toBeDisabled();
    await expect(locked).toHaveAttribute('aria-checked', 'true');

    await composition.getByRole('checkbox', { name: 'Équipe 05' }).click();
    await expect(
      composition.getByRole('checkbox', { name: 'Équipe 05' }),
    ).toHaveAttribute('aria-checked', 'true');
    await composition.getByRole('checkbox', { name: 'Équipe 05' }).click();
    await expect(
      composition.getByRole('checkbox', { name: 'Équipe 05' }),
    ).toHaveAttribute('aria-checked', 'false');
    await composition.getByRole('checkbox', { name: 'Équipe 05' }).click();
    await composition
      .getByRole('button', { name: 'Enregistrer', exact: true })
      .click();
    await expect(composition).toHaveCount(0);

    await page.getByRole('button', { name: 'Placer manuellement' }).click();
    await page.getByRole('menuitem', { name: /S1/ }).click();
    const place = page.getByRole('dialog', {
      name: /Placement — .* — S1/,
    });
    await place.getByRole('radio', { name: 'Équipe 05' }).click();
    await place.getByRole('button', { name: 'Enregistrer' }).click();
    await expect(place).toHaveCount(0);
    await expect(
      page.locator('.schematic-cup').getByText('Équipe 05'),
    ).toBeVisible();

    const placed = await readOverview(request, stageId);
    expect(placed.slots.find((slot) => slot.slotKey === 'S1')?.entryId).toBe(
      entryIds[4],
    );
  });
});
