import { expect, test, type APIRequestContext } from '@playwright/test';
import { playUpApiBase, stageRulesVersion } from './hostSeed';

/**
 * Host + PostgreSQL E2E — attention opens the destination and applies qualification there.
 */
test.describe('Play’Up business (Host + PostgreSQL)', () => {
  test('attention opens the destination qualifiers and applies qualification', async ({
    page,
    request,
  }) => {
    test.setTimeout(120_000);
    const suffix = crypto.randomUUID().slice(0, 8);
    const competitionId = await postId(request, '/competitions', {
      name: `Qualif destination ${suffix}`,
    });
    const north = await addEntry(request, competitionId, `Nord ${suffix}`);
    const south = await addEntry(request, competitionId, `Sud ${suffix}`);
    const east = await addEntry(request, competitionId, `Est ${suffix}`);
    const west = await addEntry(request, competitionId, `Ouest ${suffix}`);

    const groupsId = await postId(
      request,
      `/competitions/${competitionId}/stages`,
      {
        format: 'Groups',
        name: 'Poules',
        groupCapacities: [2, 2],
      },
    );
    const cupId = await postId(
      request,
      `/competitions/${competitionId}/stages`,
      {
        format: 'Cup',
        name: 'Coupe',
        bracketSize: 4,
      },
    );
    const groups = await readStage(request, groupsId);
    const groupA = groups.groups?.[0];
    const groupB = groups.groups?.[1];
    if (!groupA || !groupB) {
      throw new Error('Groups stage is missing its two groups.');
    }

    await sendOk(request, 'PUT', `/stages/${groupsId}/manual-entries`, {
      entryIds: [north, south, east, west],
      expectedEntryIds: [],
    });
    await sendOk(
      request,
      'PUT',
      `/stages/${groupsId}/groups/${groupA.id}/membership`,
      {
        entryIds: [north, south],
        expectedEntryIds: [],
      },
    );
    await sendOk(
      request,
      'PUT',
      `/stages/${groupsId}/groups/${groupB.id}/membership`,
      {
        entryIds: [east, west],
        expectedEntryIds: [],
      },
    );
    await sendOk(request, 'PUT', `/stages/${groupsId}/qualification-rules`, {
      expectedVersion: await stageRulesVersion(
        request,
        groupsId,
        'qualificationRulesVersion',
      ),
      intents: [
        {
          intentId: crypto.randomUUID(),
          order: 1,
          sourceKind: 'EachGroup',
          positionFrom: 1,
          positionTo: 1,
          destinationStageId: cupId,
          destinationSlotKeys: ['S1', 'S2'],
        },
      ],
    });
    await sendOk(request, 'POST', `/stages/${groupsId}/prepare`);
    await sendOk(request, 'POST', `/competitions/${competitionId}/prepare`);
    await sendOk(request, 'POST', `/stages/${groupsId}/matches/materialize`);
    await sendOk(request, 'POST', `/stages/${groupsId}/start`);

    const strength = new Map<string, number>([
      [north, 4],
      [south, 1],
      [east, 3],
      [west, 1],
    ]);
    for (const match of await readMatches(request, groupsId)) {
      const home = strength.get(match.homeEntryId) ?? 0;
      const away = strength.get(match.awayEntryId) ?? 0;
      await sendOk(request, 'POST', `/matches/${match.matchId}/start`);
      await sendOk(request, 'POST', `/matches/${match.matchId}/finish`, {
        type: 'Played',
        homeGoals: home > away ? 2 : 0,
        awayGoals: home > away ? 0 : 2,
        expectedRunningScore: { homeGoals: 0, awayGoals: 0 },
      });
    }

    await page.goto(`/competitions/${competitionId}`);
    await page.getByRole('button', { name: /À traiter/ }).click();
    const drawer = page.getByRole('dialog', { name: /À traiter/ });
    await expect(drawer).toBeVisible();
    const destination = page.waitForURL(
      new RegExp(
        `/competitions/${competitionId}/structure\\?stage=${cupId}.*focus=composition-qualifiers`,
      ),
    );
    await drawer
      .getByRole('link', { name: /Qualification en attente/i })
      .first()
      .click();
    await destination;
    await expect(page.getByRole('dialog')).toHaveCount(0);

    const qualifiers = page.locator('#composition-qualifiers');
    await expect(
      qualifiers.getByRole('button', {
        name: 'Appliquer la qualification — Poules',
      }),
    ).toBeFocused();
    for (const team of [`Nord ${suffix}`, `Est ${suffix}`]) {
      await expect(qualifiers.getByText(team)).toBeVisible();
    }
    await expect(qualifiers.getByText('à appliquer')).toHaveCount(2);
    await expect(page.locator('[data-slot-key="S1"]')).not.toContainText(
      `Nord ${suffix}`,
    );

    const applyQualification = page.waitForResponse(
      (response) =>
        response.request().method() === 'POST' &&
        response.url().includes('/qualification/apply') &&
        response.ok(),
    );
    await page
      .getByRole('button', { name: 'Appliquer la qualification — Poules' })
      .click();
    await applyQualification;
    await expect(page.locator('[data-slot-key="S1"]')).toContainText(
      `Nord ${suffix}`,
    );
    await expect(page.locator('[data-slot-key="S2"]')).toContainText(
      `Est ${suffix}`,
    );
    await expect(qualifiers.getByText('à appliquer')).toHaveCount(0);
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
): Promise<{ groups?: { id: string }[] }> {
  const response = await request.get(`${playUpApiBase()}/stages/${stageId}`);
  if (!response.ok()) {
    throw new Error(`GET stage ${stageId} failed.`);
  }
  return (await response.json()) as { groups?: { id: string }[] };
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
