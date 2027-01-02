import { expect, test } from '@playwright/test';
import {
  createIsolatedCompetition,
  findFixtureMatchIds,
  playUpApiBase,
  seedCupTreeTeams,
} from './hostSeed';

type MatchDetail = {
  home?: { entryId?: string | null };
  away?: { entryId?: string | null };
};

function matchEntryIds(detail: MatchDetail): {
  homeEntryId: string | null;
  awayEntryId: string | null;
} {
  return {
    homeEntryId: detail.home?.entryId ?? null,
    awayEntryId: detail.away?.entryId ?? null,
  };
}

async function readMatch(
  request: Parameters<Parameters<typeof test>[1]>[0]['request'],
  matchId: string,
): Promise<MatchDetail> {
  const response = await request.get(`${playUpApiBase()}/matches/${matchId}`);
  if (!response.ok()) {
    throw new Error(
      `GET /api/matches/${matchId} failed (${response.status()}): ${await response.text()}`,
    );
  }
  return (await response.json()) as MatchDetail;
}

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
    const text = await response.text();
    throw new Error(`${method} ${path} failed (${response.status()}): ${text}`);
  }
}

/**
 * Coupe 8 — paire P2 (S3/S4) matérialisée à vide : placement et retrait manuels
 * synchronisent le match (PR1).
 */
test.describe('Play’Up business (Host + PostgreSQL)', () => {
  test('Cup — placer et retirer après création des matchs', async ({
    page,
    request,
  }) => {
    const competitionId = await createIsolatedCompetition(
      request,
      'Cup E2E sync',
    );
    const entryIds = await seedCupTreeTeams(request, competitionId, 8);

    const structureCreate = await request.post(
      `${playUpApiBase()}/competitions/${competitionId}/structure`,
      { data: { format: 'Cup', bracketSize: 8 } },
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
      entryIds,
      expectedEntryIds: [],
    });
    await apiOk(request, 'PUT', `/stages/${stageId}/slots/S1/assignment`, {
      entryId: entryIds[0],
      expectedEntryId: null,
    });
    await apiOk(request, 'PUT', `/stages/${stageId}/slots/S2/assignment`, {
      entryId: entryIds[1],
      expectedEntryId: null,
    });
    await apiOk(request, 'POST', `/stages/${stageId}/prepare`);
    await apiOk(request, 'POST', `/competitions/${competitionId}/prepare`);
    await apiOk(
      request,
      'POST',
      `/stages/${stageId}/matches/materialize-from-slots`,
      { planEntireRound: true },
    );

    const deferredMatchId = (
      await findFixtureMatchIds(request, stageId, 'P2')
    )[0];
    if (!deferredMatchId) {
      throw new Error('Expected materialized match for bracket pair P2.');
    }

    await page.goto(
      `/competitions/${competitionId}/structure?stage=${stageId}`,
    );
    await expect(
      page.getByRole('heading', { name: 'Structure' }),
    ).toBeVisible();
    await page.getByRole('button', { name: 'Placer manuellement' }).click();
    await page.getByRole('menuitem', { name: /S3/ }).click();
    const placeS3 = page.getByRole('dialog', {
      name: /Placement — .* — S3/,
    });
    await placeS3.getByRole('radio', { name: 'Équipe 03' }).click();
    await placeS3.getByRole('button', { name: 'Enregistrer' }).click();
    await expect(placeS3).toHaveCount(0);

    await page.getByRole('button', { name: 'Placer manuellement' }).click();
    await page.getByRole('menuitem', { name: /S4/ }).click();
    const placeS4 = page.getByRole('dialog', {
      name: /Placement — .* — S4/,
    });
    await placeS4.getByRole('radio', { name: 'Équipe 04' }).click();
    await placeS4.getByRole('button', { name: 'Enregistrer' }).click();
    await expect(placeS4).toHaveCount(0);

    await expect(
      page.locator('.schematic-cup').getByText('Équipe 03'),
    ).toBeVisible();
    await expect(
      page.locator('.schematic-cup').getByText('Équipe 04'),
    ).toBeVisible();

    const filled = matchEntryIds(await readMatch(request, deferredMatchId));
    expect(filled.homeEntryId).toBe(entryIds[2]);
    expect(filled.awayEntryId).toBe(entryIds[3]);

    await apiOk(
      request,
      'DELETE',
      `/stages/${stageId}/slots/S3/assignment?expectedEntryId=${entryIds[2]}`,
    );

    const cleared = matchEntryIds(await readMatch(request, deferredMatchId));
    expect(cleared.homeEntryId).toBeNull();
    expect(cleared.awayEntryId).toBe(entryIds[3]);

    await page.reload();
    await expect(
      page.getByRole('heading', { name: 'Structure' }),
    ).toBeVisible();
    await expect(
      page.locator('.schematic-cup').getByText('Équipe 03'),
    ).toHaveCount(0);
    await expect(
      page.locator('.schematic-cup').getByText('Équipe 04'),
    ).toBeVisible();
  });
});
