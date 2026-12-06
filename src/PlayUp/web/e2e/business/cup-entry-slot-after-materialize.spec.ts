import { expect, test } from '@playwright/test';
import { playUpApiBase } from './hostSeed';

type StructureView = {
  format: { primaryStageId?: string | null };
  stages: { stageId: string }[];
};

type MatchDetail = {
  homeEntryId: string | null;
  awayEntryId: string | null;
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
    const text = await response.text();
    throw new Error(`${method} ${path} failed (${response.status()}): ${text}`);
  }
}

/**
 * Coupe 8 — une paire d'entrée matérialisée, une paire différée : placement manuel
 * et retrait synchronisent les participants du match (PR1).
 */
test.describe('Play’Up business (Host + PostgreSQL)', () => {
  test('Cup — placer et retirer après création des matchs', async ({
    page,
    request,
  }) => {
    const competitionId = (
      await (
        await request.post(`${playUpApiBase()}/competitions`, {
          data: { name: `Cup E2E sync ${crypto.randomUUID()}` },
        })
      ).json()
    ).id as string;

    const stageResponse = await request.post(
      `${playUpApiBase()}/competitions/${competitionId}/stages`,
      {
        data: { format: 'Cup', name: 'Tableau', bracketSize: 8 },
      },
    );
    const stageId = ((await stageResponse.json()) as { id: string }).id;

    const entryIds: string[] = [];
    for (let index = 1; index <= 8; index++) {
      const created = await request.post(
        `${playUpApiBase()}/competitions/${competitionId}/entries`,
        { data: { name: `Équipe ${index}` } },
      );
      entryIds.push(((await created.json()) as { id: string }).id);
    }

    await apiOk(request, 'PUT', `/stages/${stageId}/affectation`, {
      entryIds,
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
    const materialize = await request.post(
      `${playUpApiBase()}/stages/${stageId}/matches/materialize-from-slots`,
    );
    expect(materialize.ok()).toBeTruthy();
    const materializeBody = (await materialize.json()) as {
      attachedMatchIds: string[];
    };
    const deferredMatchId = materializeBody.attachedMatchIds.at(-1);
    if (!deferredMatchId) {
      throw new Error(
        'Expected at least one materialized match from partial cup.',
      );
    }

    await apiOk(request, 'PUT', `/stages/${stageId}/slots/S3/assignment`, {
      entryId: entryIds[2],
      expectedEntryId: null,
    });
    await apiOk(request, 'PUT', `/stages/${stageId}/slots/S4/assignment`, {
      entryId: entryIds[3],
      expectedEntryId: null,
    });

    const filled = await request.get(
      `${playUpApiBase()}/matches/${deferredMatchId}`,
    );
    const filledBody = (await filled.json()) as MatchDetail;
    expect(filledBody.homeEntryId).toBeTruthy();
    expect(filledBody.awayEntryId).toBeTruthy();

    await page.goto(
      `/competitions/${competitionId}/structure?stage=${stageId}`,
    );
    await expect(
      page.getByRole('heading', { name: 'Structure' }),
    ).toBeVisible();

    await apiOk(
      request,
      'DELETE',
      `/stages/${stageId}/slots/S3/assignment?expectedEntryId=${entryIds[2]}`,
    );

    const cleared = await request.get(
      `${playUpApiBase()}/matches/${deferredMatchId}`,
    );
    const clearedBody = (await cleared.json()) as MatchDetail;
    expect(clearedBody.homeEntryId).toBeNull();
    expect(clearedBody.awayEntryId).toBeTruthy();

    const structure = (await (
      await request.get(
        `${playUpApiBase()}/competitions/${competitionId}/structure`,
      )
    ).json()) as StructureView;
    expect(structure.stages.some((stage) => stage.stageId === stageId)).toBe(
      true,
    );
  });
});
