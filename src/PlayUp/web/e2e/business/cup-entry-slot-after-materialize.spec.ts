import { expect, test } from '@playwright/test';
import {
  createIsolatedCompetition,
  playUpApiBase,
  seedCupTreeTeams,
} from './hostSeed';

type StructureView = {
  format: { primaryStageId?: string | null };
  stages: { stageId: string }[];
};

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
      `GET /matches/${matchId} failed (${response.status()}): ${await response.text()}`,
    );
  }
  return (await response.json()) as MatchDetail;
}

async function findUnresolvedMatchId(
  request: Parameters<Parameters<typeof test>[1]>[0]['request'],
  matchIds: string[],
): Promise<string> {
  for (const matchId of matchIds) {
    const { homeEntryId, awayEntryId } = matchEntryIds(
      await readMatch(request, matchId),
    );
    if (!homeEntryId || !awayEntryId) {
      return matchId;
    }
  }
  throw new Error('Expected at least one match with unresolved participants.');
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
 * Coupe 8 — une paire d'entrée matérialisée, une paire différée : placement manuel
 * et retrait synchronisent les participants du match (PR1).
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
    await apiOk(request, 'POST', `/competitions/${competitionId}/prepare`);
    const materialize = await request.post(
      `${playUpApiBase()}/stages/${stageId}/matches/materialize-from-slots`,
      { data: { planEntireRound: true } },
    );
    expect(materialize.ok()).toBeTruthy();
    const materializeBody = (await materialize.json()) as {
      attachedMatchIds: string[];
    };
    const deferredMatchId = await findUnresolvedMatchId(
      request,
      materializeBody.attachedMatchIds,
    );

    await apiOk(request, 'PUT', `/stages/${stageId}/slots/S3/assignment`, {
      entryId: entryIds[2],
      expectedEntryId: null,
    });
    await apiOk(request, 'PUT', `/stages/${stageId}/slots/S4/assignment`, {
      entryId: entryIds[3],
      expectedEntryId: null,
    });

    const filled = matchEntryIds(await readMatch(request, deferredMatchId));
    expect(filled.homeEntryId).toBeTruthy();
    expect(filled.awayEntryId).toBeTruthy();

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

    const cleared = matchEntryIds(await readMatch(request, deferredMatchId));
    expect(cleared.homeEntryId).toBeNull();
    expect(cleared.awayEntryId).toBeTruthy();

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
