import { expect, test } from '@playwright/test';

import { expectCupSlotsTextVisible } from './cupSlotTextFit';
import {
  applyFixtureProgressionViaApi,
  configureCompetitionCupTree,
  createIsolatedCompetition,
  fillCupTreeEntryRoundSlots,
  finishScheduledMatchViaApi,
  findFixtureMatchIds,
  openSportiveExploitation,
  playUpApiBase,
  readFixtureIdForPair,
  readStageOverview,
  readStructureStageHub,
} from './hostSeed';
import {
  applyProgressionFromOverview,
  clickCreateMatchesInMatchesTile,
  expectSchematicCupRounds,
  overrideRoundSingleLeg,
  scrollSchematicToEnd,
  setStageDefaultTwoLegs,
} from './cup-tree-e2e-ui';

test.describe('Coupe multi-tours — parcours 8 × 4 (Host + PostgreSQL)', () => {
  test.describe.configure({ mode: 'serial' });

  const shape = {
    firstRoundConfrontations: 8,
    roundCount: 4,
    thirdPlace: true,
  } as const;

  let competitionId = '';
  let stageId = '';

  test.beforeAll(async ({ request }) => {
    competitionId = await createIsolatedCompetition(request, 'E2E 8×4 PF');
    const shell = await configureCompetitionCupTree(
      request,
      competitionId,
      shape,
      'Phase finale',
    );
    stageId = shell.stageId;
    await fillCupTreeEntryRoundSlots(request, competitionId, stageId, 8);
  });

  test('Parcours unique 8×4 : format, matérialisation UI complète en Ready, Start, progression', async ({
    page,
    request,
  }) => {
    const journeyCompetitionId = await createIsolatedCompetition(
      request,
      'E2E 8×4 Parcours',
    );
    const journeyShell = await configureCompetitionCupTree(
      request,
      journeyCompetitionId,
      shape,
      'Phase finale',
    );
    await fillCupTreeEntryRoundSlots(
      request,
      journeyCompetitionId,
      journeyShell.stageId,
      8,
    );

    await page.goto(
      `/competitions/${journeyCompetitionId}/structure?stage=${journeyShell.stageId}`,
    );
    await setStageDefaultTwoLegs(page);
    await overrideRoundSingleLeg(page, 'Tour 4');
    await sendPrepare(request, journeyCompetitionId, journeyShell.stageId);

    const hubReady = await readStructureStageHub(
      request,
      journeyCompetitionId,
      journeyShell.stageId,
    );
    expect(hubReady.status).toBe('Ready');

    const roundSamples = ['P1', 'T2-P1', 'T3-P1', 'PF-P1'] as const;
    for (const samplePairKey of roundSamples) {
      await materializeNextCupRoundViaMatchesTile(
        page,
        request,
        journeyCompetitionId,
        journeyShell.stageId,
        samplePairKey,
      );
    }

    const startPhase = page.getByRole('button', { name: /Démarrer la phase/i });
    await expect(startPhase).toBeEnabled();
    const stageStartResponse = page.waitForResponse(
      (response) =>
        response.request().method() === 'POST' &&
        response.url().includes(`/stages/${journeyShell.stageId}/start`),
    );
    await startPhase.click();
    expect((await stageStartResponse).ok()).toBeTruthy();
    const competitionStart = await request.post(
      `${playUpApiBase()}/competitions/${journeyCompetitionId}/start`,
    );
    expect(competitionStart.ok()).toBeTruthy();

    await expect
      .poll(
        async () =>
          (
            await readStructureStageHub(
              request,
              journeyCompetitionId,
              journeyShell.stageId,
            )
          ).status,
      )
      .toBe('Running');

    const beforePlay = await readStageOverview(request, journeyShell.stageId);
    const p1HomeEntryId = beforePlay.slots.find(
      (slot) => slot.slotKey === 'S1',
    )?.entryId;
    const winnerDisplayName =
      beforePlay.slots.find((slot) => slot.slotKey === 'S1')?.displayName ??
      'Équipe 01';
    expect(p1HomeEntryId).toBeTruthy();

    const p1MatchIds = await findFixtureMatchIds(
      request,
      journeyShell.stageId,
      'P1',
    );
    expect(p1MatchIds.length).toBeGreaterThanOrEqual(1);
    for (const matchId of p1MatchIds) {
      await finishCupLegWithWinner(request, matchId, p1HomeEntryId!, {
        win: 2,
        lose: 1,
      });
    }

    await page.goto(`/competitions/${journeyCompetitionId}`);
    await applyProgressionFromOverview(page);

    const afterPlay = await readStageOverview(request, journeyShell.stageId);
    const t2Home = afterPlay.slots.find((slot) => slot.slotKey === 'T2-S1');
    expect(t2Home?.entryId).toBe(p1HomeEntryId);
    expect(t2Home?.displayName).toBe(winnerDisplayName);
  });

  test('Format 2 manches puis finale à 1 manche (tuile Format de confrontation)', async ({
    page,
    request,
  }) => {
    const formatCompetitionId = await createIsolatedCompetition(
      request,
      'E2E 8×4 Format',
    );
    const formatShell = await configureCompetitionCupTree(
      request,
      formatCompetitionId,
      shape,
      'Phase finale',
    );
    await page.goto(
      `/competitions/${formatCompetitionId}/structure?stage=${formatShell.stageId}`,
    );
    await setStageDefaultTwoLegs(page);
    await overrideRoundSingleLeg(page, 'Tour 4');
    const panel = page.locator('#tile-confrontation');
    await expect(panel).toContainText('Aller-retour');
    await expect(panel).toContainText('Tour 4');
    await expect(panel).toContainText('Match unique');
  });

  test('Prépare et démarre avec le tour 1 rempli (tours suivants vides)', async ({
    page,
    request,
  }) => {
    const startCompetitionId = await createIsolatedCompetition(
      request,
      'E2E 8×4 Start',
    );
    const startShell = await configureCompetitionCupTree(
      request,
      startCompetitionId,
      shape,
      'Phase finale',
    );
    await fillCupTreeEntryRoundSlots(
      request,
      startCompetitionId,
      startShell.stageId,
      8,
    );
    await sendPrepare(request, startCompetitionId, startShell.stageId);

    await page.goto(
      `/competitions/${startCompetitionId}/structure?stage=${startShell.stageId}`,
    );
    await clickCreateMatchesInMatchesTile(page);

    expect(
      (await findFixtureMatchIds(request, startShell.stageId, 'P1')).length,
    ).toBeGreaterThan(0);
    await expectBracketPairHasNoAttachedMatches(
      request,
      startShell.stageId,
      'T2-P1',
    );
    await expectBracketPairHasNoAttachedMatches(
      request,
      startShell.stageId,
      'T3-P1',
    );
    await expectBracketPairHasNoAttachedMatches(
      request,
      startShell.stageId,
      'PF-P1',
    );

    const startPhase = page.getByRole('button', { name: /Démarrer la phase/i });
    await expect(startPhase).toBeEnabled();
    const stageStartResponse = page.waitForResponse(
      (response) =>
        response.request().method() === 'POST' &&
        response.url().includes(`/stages/${startShell.stageId}/start`),
    );
    await startPhase.click();
    const stageStart = await stageStartResponse;
    expect(stageStart.ok()).toBeTruthy();

    const competitionStart = await request.post(
      `${playUpApiBase()}/competitions/${startCompetitionId}/start`,
    );
    expect(competitionStart.ok()).toBeTruthy();

    await expect
      .poll(
        async () =>
          (
            await readStructureStageHub(
              request,
              startCompetitionId,
              startShell.stageId,
            )
          ).status,
      )
      .toBe('Running');
    const hub = await readStructureStageHub(
      request,
      startCompetitionId,
      startShell.stageId,
    );
    expect(hub.status).toBe('Running');
    const competitionOverview = await request.get(
      `${playUpApiBase()}/competitions/${startCompetitionId}/overview`,
    );
    expect(
      ((await competitionOverview.json()) as { status: string }).status,
    ).toBe('Running');

    await page.goto(`/competitions/${startCompetitionId}`);
    await expect(page.getByText('Phase finale')).toBeVisible();
  });

  test('Matérialise les tours 1 et 2 en Ready (UI) et expose la petite finale sur le schéma', async ({
    page,
    request,
  }) => {
    await sendPrepare(request, competitionId, stageId);

    await page.goto(
      `/competitions/${competitionId}/structure?stage=${stageId}`,
    );
    await expectSchematicCupRounds(page, 4);
    await expect(
      page.locator('.schematic-cup').getByText('Petite finale'),
    ).toBeVisible();
    await scrollSchematicToEnd(page);
    await expectCupSlotsTextVisible(page);

    const hubBeforeStart = await readStructureStageHub(
      request,
      competitionId,
      stageId,
    );
    expect(hubBeforeStart.cupShape).toMatchObject(shape);
    expect(hubBeforeStart.cupShape?.roundCount).toBe(4);
    expect(hubBeforeStart.progressionPathCount).toBe(0);
    expect(hubBeforeStart.progressionIntents ?? []).toHaveLength(0);
    const competitiveRounds =
      hubBeforeStart.cupTreeRounds?.filter(
        (round) => round.cupTreeRoundNumber > 0,
      ) ?? [];
    expect(competitiveRounds).toHaveLength(4);
    expect(
      hubBeforeStart.cupTreeRounds?.find(
        (round) => round.cupTreeRoundNumber === 0,
      )?.name,
    ).toMatch(/Petite finale/i);

    await clickCreateMatchesInMatchesTile(page);
    expect(
      (await findFixtureMatchIds(request, stageId, 'P1')).length,
    ).toBeGreaterThan(0);

    await page.goto(
      `/competitions/${competitionId}/structure?stage=${stageId}`,
    );
    await clickCreateMatchesInMatchesTile(page);
    expect(
      (await findFixtureMatchIds(request, stageId, 'T2-P1')).length,
    ).toBeGreaterThan(0);
    await expectBracketPairHasNoAttachedMatches(request, stageId, 'T3-P1');
    await expectBracketPairHasNoAttachedMatches(request, stageId, 'PF-P1');

    await page.goto(
      `/competitions/${competitionId}/structure?stage=${stageId}`,
    );
    await scrollSchematicToEnd(page);
    await expect(
      page.locator('.schematic-cup').getByText('Petite finale'),
    ).toBeVisible();
  });

  test('Refuse la matérialisation aval une fois la phase en Running (garde Ready — hors correctif produit)', async ({
    request,
  }) => {
    const probeCompetitionId = await createIsolatedCompetition(
      request,
      'E2E 8×4 Mat bloc',
    );
    const probeShell = await configureCompetitionCupTree(
      request,
      probeCompetitionId,
      shape,
      'Phase finale',
    );
    await fillCupTreeEntryRoundSlots(
      request,
      probeCompetitionId,
      probeShell.stageId,
      8,
    );
    await sendPrepare(request, probeCompetitionId, probeShell.stageId);
    await request.post(
      `${playUpApiBase()}/stages/${probeShell.stageId}/matches/materialize-from-slots`,
      { data: { planEntireRound: true } },
    );
    await openSportiveExploitation(
      request,
      probeCompetitionId,
      probeShell.stageId,
    );

    const materializeWhileRunning = await request.post(
      `${playUpApiBase()}/stages/${probeShell.stageId}/matches/materialize-from-slots`,
      { data: { planEntireRound: true } },
    );
    expect(materializeWhileRunning.status()).toBe(400);
    const problem = (await materializeWhileRunning.json()) as {
      code?: string;
      detail?: string;
    };
    expect(problem.code).toBe('Application.StructureNotMutable');
    expect(problem.detail).toBe(
      "Matches can only be materialized while stage status is Ready (current: 'Running').",
    );
  });

  test('Applique la progression depuis la vue d’ensemble (idempotent)', async ({
    page,
    request,
  }) => {
    const progressionCompetitionId = await createIsolatedCompetition(
      request,
      'E2E 8×4 Prog',
    );
    const progressionShell = await configureCompetitionCupTree(
      request,
      progressionCompetitionId,
      shape,
      'Phase finale',
    );
    await fillCupTreeEntryRoundSlots(
      request,
      progressionCompetitionId,
      progressionShell.stageId,
      8,
    );
    await sendPrepare(
      request,
      progressionCompetitionId,
      progressionShell.stageId,
    );
    const materializeT1 = await request.post(
      `${playUpApiBase()}/stages/${progressionShell.stageId}/matches/materialize-from-slots`,
      { data: { planEntireRound: true } },
    );
    expect(materializeT1.ok()).toBeTruthy();

    await openSportiveExploitation(
      request,
      progressionCompetitionId,
      progressionShell.stageId,
    );

    const beforePlay = await readStageOverview(
      request,
      progressionShell.stageId,
    );
    const p1HomeEntryId = beforePlay.slots.find(
      (slot) => slot.slotKey === 'S1',
    )?.entryId;
    expect(p1HomeEntryId).toBeTruthy();

    const p1MatchIds = await findFixtureMatchIds(
      request,
      progressionShell.stageId,
      'P1',
    );
    await finishScheduledMatchViaApi(request, p1MatchIds[0]!, 2, 1);

    await page.goto(`/competitions/${progressionCompetitionId}`);
    await applyProgressionFromOverview(page);

    const afterPlay = await readStageOverview(
      request,
      progressionShell.stageId,
    );
    expect(
      afterPlay.slots.find((slot) => slot.slotKey === 'T2-S1')?.entryId,
    ).toBe(p1HomeEntryId);

    const p1FixtureId = await readFixtureIdForPair(
      request,
      progressionShell.stageId,
      'P1',
    );
    await applyFixtureProgressionViaApi(
      request,
      progressionShell.stageId,
      p1FixtureId,
    );

    await page.goto(
      `/competitions/${progressionCompetitionId}/structure?stage=${progressionShell.stageId}`,
    );
    await expect(
      page.getByRole('button', { name: 'Appliquer la progression' }),
    ).toHaveCount(0);
    await page.reload();
    await expect(
      page.getByRole('link', { name: /Progression en attente/i }),
    ).toBeHidden();
  });
});

async function sendPrepare(
  request: import('@playwright/test').APIRequestContext,
  competitionId: string,
  stageId: string,
): Promise<void> {
  const stage = await request.post(
    `${playUpApiBase()}/stages/${stageId}/prepare`,
  );
  expect(stage.ok()).toBeTruthy();
  const competition = await request.post(
    `${playUpApiBase()}/competitions/${competitionId}/prepare`,
  );
  expect(competition.ok()).toBeTruthy();
}

async function expectBracketPairHasNoAttachedMatches(
  request: import('@playwright/test').APIRequestContext,
  stageId: string,
  pairKey: string,
): Promise<void> {
  const overview = await readStageOverview(request, stageId);
  const pair = overview.bracketPairs.find((row) => row.pairKey === pairKey);
  expect(pair).toBeTruthy();
  const fixture = overview.rounds
    .flatMap((round) => round.fixtures)
    .find(
      (row) =>
        row.slotAKey === pair!.slotAKey && row.slotBKey === pair!.slotBKey,
    );
  expect(fixture?.attachments?.length ?? 0).toBe(0);
}

async function finishCupLegWithWinner(
  request: import('@playwright/test').APIRequestContext,
  matchId: string,
  winnerEntryId: string,
  score: { win: number; lose: number },
): Promise<void> {
  const matchResponse = await request.get(
    `${playUpApiBase()}/matches/${matchId}`,
  );
  expect(matchResponse.ok()).toBeTruthy();
  const matchBody = (await matchResponse.json()) as {
    home?: { entryId?: string };
    away?: { entryId?: string };
  };
  const homeWins = matchBody.home?.entryId === winnerEntryId;
  await finishScheduledMatchViaApi(
    request,
    matchId,
    homeWins ? score.win : score.lose,
    homeWins ? score.lose : score.win,
  );
}

async function materializeNextCupRoundViaMatchesTile(
  page: import('@playwright/test').Page,
  request: import('@playwright/test').APIRequestContext,
  competitionId: string,
  stageId: string,
  samplePairKey: string,
): Promise<void> {
  await page.goto(`/competitions/${competitionId}/structure?stage=${stageId}`);
  await clickCreateMatchesInMatchesTile(page);
  expect(
    (await findFixtureMatchIds(request, stageId, samplePairKey)).length,
  ).toBeGreaterThan(0);
}
