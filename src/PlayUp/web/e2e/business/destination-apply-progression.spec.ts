import { expect, test, type APIRequestContext } from '@playwright/test';
import { playUpApiBase, stageRulesVersion } from './hostSeed';

/**
 * Host + PostgreSQL E2E — apply progression from the destination toward a Population.
 */
test.describe('Play’Up business (Host + PostgreSQL)', () => {
  test('destination applies progression toward a Population', async ({
    page,
    request,
  }) => {
    test.setTimeout(120_000);
    const suffix = crypto.randomUUID().slice(0, 8);
    const competitionId = await postId(request, '/competitions', {
      name: `Progression destination ${suffix}`,
    });
    const north = await addEntry(request, competitionId, `Nord ${suffix}`);
    const south = await addEntry(request, competitionId, `Sud ${suffix}`);

    const cupId = await postId(
      request,
      `/competitions/${competitionId}/stages`,
      {
        format: 'Cup',
        name: 'Demi',
        bracketSize: 2,
      },
    );
    const nextId = await postId(
      request,
      `/competitions/${competitionId}/stages`,
      {
        format: 'Championship',
        name: 'Suite',
        matchGenerationFormat: 'SingleRoundRobin',
      },
    );
    const cup = await readStage(request, cupId);
    const roundId = cup.rounds?.[0]?.id;
    if (!roundId) {
      throw new Error('Cup stage is missing its first round.');
    }

    await sendOk(request, 'PUT', `/stages/${cupId}/manual-entries`, {
      entryIds: [north, south],
      expectedEntryIds: [],
    });
    await sendOk(request, 'PUT', `/stages/${cupId}/slots/S1/assignment`, {
      entryId: north,
      expectedEntryId: null,
    });
    await sendOk(request, 'PUT', `/stages/${cupId}/slots/S2/assignment`, {
      entryId: south,
      expectedEntryId: null,
    });
    await sendOk(request, 'PUT', `/stages/${cupId}/progression-rules`, {
      expectedVersion: await stageRulesVersion(
        request,
        cupId,
        'progressionRulesVersion',
      ),
      intents: [
        {
          intentId: crypto.randomUUID(),
          order: 1,
          roundId,
          outcome: 'Winner',
          destinationStageId: nextId,
        },
      ],
    });
    await sendOk(request, 'PUT', `/stages/${cupId}/tie-format`, {
      clear: false,
      numberOfLegs: 1,
      hasExtraTimeRule: true,
      hasPenaltyShootoutRule: true,
    });
    await sendOk(request, 'POST', `/stages/${cupId}/prepare`);
    await sendOk(request, 'POST', `/competitions/${competitionId}/prepare`);
    await sendOk(
      request,
      'POST',
      `/stages/${cupId}/matches/materialize-from-slots`,
      { pairKeys: ['P1'] },
    );
    await sendOk(request, 'POST', `/stages/${cupId}/start`);

    for (const match of await readMatches(request, cupId)) {
      await sendOk(request, 'POST', `/matches/${match.matchId}/start`);
      await sendOk(request, 'POST', `/matches/${match.matchId}/finish`, {
        type: 'Played',
        homeGoals: match.homeEntryId === north ? 2 : 0,
        awayGoals: match.homeEntryId === north ? 0 : 2,
        expectedRunningScore: { homeGoals: 0, awayGoals: 0 },
      });
    }

    await page.goto(
      `/competitions/${competitionId}/structure?stage=${nextId}&focus=composition-qualifiers`,
    );
    await expect(page.getByText(`Nord ${suffix}`)).toBeVisible();
    await expect(page.getByText('à appliquer')).toBeVisible();
    const apply = page.waitForResponse(
      (response) =>
        response.request().method() === 'POST' &&
        response.url().includes('/apply-progression') &&
        response.ok(),
    );
    await page
      .getByRole('button', { name: 'Appliquer la progression — Demi' })
      .click();
    await apply;
    await expect(page.getByText(`Nord ${suffix}`)).toBeVisible();
    await expect(page.getByText('à appliquer')).toHaveCount(0);
    await expect(page.locator('#tile-places')).toContainText(`Nord ${suffix}`);
  });
});

async function postId(
  request: APIRequestContext,
  path: string,
  data: unknown,
): Promise<string> {
  const response = await request.post(`${playUpApiBase()}${path}`, { data });
  if (!response.ok()) {
    throw new Error(
      `POST ${path} failed (${response.status()}): ${await response.text()}`,
    );
  }
  const body = (await response.json()) as { id?: string; stageId?: string };
  const id = body.stageId ?? body.id;
  if (!id) {
    throw new Error(`POST ${path} returned no id.`);
  }
  return id;
}

async function addEntry(
  request: APIRequestContext,
  competitionId: string,
  displayName: string,
): Promise<string> {
  const response = await request.post(
    `${playUpApiBase()}/competitions/${competitionId}/entries`,
    { data: { displayName } },
  );
  if (!response.ok()) {
    throw new Error(
      `POST entry failed (${response.status()}): ${await response.text()}`,
    );
  }
  const view = (await response.json()) as {
    participants?: { entries?: { entryId: string; displayName?: string }[] };
    entries?: { entryId: string; displayName?: string }[];
  };
  const entries = view.participants?.entries ?? view.entries ?? [];
  const created = entries.find((entry) => entry.displayName === displayName);
  if (!created) {
    throw new Error(`Entry "${displayName}" was not returned.`);
  }
  return created.entryId;
}

async function sendOk(
  request: APIRequestContext,
  method: 'POST' | 'PUT',
  path: string,
  data?: unknown,
): Promise<void> {
  const response = await request.fetch(`${playUpApiBase()}${path}`, {
    method,
    data,
  });
  if (!response.ok()) {
    throw new Error(
      `${method} ${path} failed (${response.status()}): ${await response.text()}`,
    );
  }
}

async function readStage(
  request: APIRequestContext,
  stageId: string,
): Promise<{ rounds?: { id: string }[] }> {
  const response = await request.get(`${playUpApiBase()}/stages/${stageId}`);
  if (!response.ok()) {
    throw new Error(`GET stage ${stageId} failed.`);
  }
  return (await response.json()) as { rounds?: { id: string }[] };
}

async function readMatches(
  request: APIRequestContext,
  stageId: string,
): Promise<{ matchId: string; homeEntryId: string; awayEntryId: string }[]> {
  const response = await request.get(
    `${playUpApiBase()}/stages/${stageId}/matches`,
  );
  if (!response.ok()) {
    throw new Error(`GET matches failed.`);
  }
  const matches = (await response.json()) as {
    matchId: string;
    home?: { entryId?: string };
    away?: { entryId?: string };
  }[];
  return matches.map((match) => {
    if (!match.home?.entryId || !match.away?.entryId) {
      throw new Error(`Stage ${stageId} has a match without both teams.`);
    }
    return {
      matchId: match.matchId,
      homeEntryId: match.home.entryId,
      awayEntryId: match.away.entryId,
    };
  });
}
