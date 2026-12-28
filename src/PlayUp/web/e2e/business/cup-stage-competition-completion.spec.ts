import { expect, test } from '@playwright/test';

import {
  applyFixtureProgressionViaApi,
  configureCompetitionCupTree,
  createIsolatedCompetition,
  fillCupTreeEntryRoundSlots,
  findFixtureMatchIds,
  finishScheduledMatchViaApi,
  openSportiveExploitation,
  playUpApiBase,
  readFixtureIdForPair,
  readStructureStageHub,
} from './hostSeed';

async function sendOk(
  request: import('@playwright/test').APIRequestContext,
  method: 'POST',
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

test.describe('Play’Up business (Host + PostgreSQL)', () => {
  test('Coupe 4 — terminer la phase seulement après la finale, puis clôturer la compétition', async ({
    page,
    request,
  }) => {
    const competitionId = await createIsolatedCompetition(
      request,
      'E2E clôture coupe',
    );
    const shell = await configureCompetitionCupTree(
      request,
      competitionId,
      {
        firstRoundConfrontations: 2,
        roundCount: 2,
        thirdPlace: false,
      },
      'Tableau',
    );
    await fillCupTreeEntryRoundSlots(request, competitionId, shell.stageId, 2);
    await sendOk(request, 'POST', `/stages/${shell.stageId}/prepare`);
    await sendOk(request, 'POST', `/competitions/${competitionId}/prepare`);
    await sendOk(
      request,
      'POST',
      `/stages/${shell.stageId}/matches/materialize-from-slots`,
      { planEntireRound: true },
    );
    await openSportiveExploitation(request, competitionId, shell.stageId);

    for (const pairKey of ['P1', 'P2']) {
      const matchIds = await findFixtureMatchIds(
        request,
        shell.stageId,
        pairKey,
      );
      expect(matchIds.length).toBeGreaterThan(0);
      await finishScheduledMatchViaApi(request, matchIds[0], 1, 0);
      await applyFixtureProgressionViaApi(
        request,
        shell.stageId,
        await readFixtureIdForPair(request, shell.stageId, pairKey),
      );
    }

    await page.goto(
      `/competitions/${competitionId}/structure?stage=${shell.stageId}`,
    );
    await expect(
      page.getByRole('heading', { name: 'Structure' }),
    ).toBeVisible();
    const completePhase = page.getByRole('button', {
      name: /clôturer la phase/i,
    });
    await expect(completePhase).toBeDisabled();
    await completePhase.hover();
    await expect(page.getByRole('tooltip')).toContainText(
      /match prévu manque encore/i,
    );

    const refused = await request.post(
      `${playUpApiBase()}/stages/${shell.stageId}/complete`,
    );
    expect(refused.status()).toBe(409);

    const overviewResponse = await request.get(
      `${playUpApiBase()}/stages/${shell.stageId}`,
    );
    expect(overviewResponse.ok()).toBe(true);
    const overview = (await overviewResponse.json()) as {
      bracketPairs: { pairKey: string }[];
    };
    const finalPair = overview.bracketPairs.find(
      (pair) => pair.pairKey !== 'P1' && pair.pairKey !== 'P2',
    );
    expect(finalPair?.pairKey).toBeTruthy();
    await sendOk(
      request,
      'POST',
      `/stages/${shell.stageId}/matches/materialize-from-slots`,
      { pairKeys: [finalPair!.pairKey] },
    );
    const finalIds = await findFixtureMatchIds(
      request,
      shell.stageId,
      finalPair!.pairKey,
    );
    expect(finalIds.length).toBeGreaterThan(0);
    await finishScheduledMatchViaApi(request, finalIds[0], 2, 1);

    await page.reload();
    await expect(completePhase).toBeEnabled();
    await completePhase.click();
    const phaseDialog = page.getByRole('dialog', { name: 'Terminer la phase' });
    await expect(phaseDialog).toBeVisible();
    await expect(phaseDialog).toContainText('Il ne reste rien à jouer.');
    await phaseDialog
      .getByRole('button', { name: 'Terminer la phase' })
      .click();
    await expect
      .poll(
        async () =>
          (await readStructureStageHub(request, competitionId, shell.stageId))
            .status,
      )
      .toBe('Completed');

    await page.goto(`/competitions/${competitionId}`);
    await page
      .getByTestId('overview-region-closure')
      .getByRole('button', { name: 'Clôturer la compétition' })
      .click();
    const competitionDialog = page.getByRole('dialog', {
      name: 'Terminer la compétition',
    });
    await expect(competitionDialog).toBeVisible();
    await competitionDialog
      .getByRole('button', { name: 'Terminer la compétition' })
      .click();
    await expect
      .poll(async () => {
        const response = await request.get(
          `${playUpApiBase()}/competitions/${competitionId}`,
        );
        const competition = (await response.json()) as { status: string };
        return competition.status;
      })
      .toBe('Completed');
    await expect
      .poll(async () => {
        const response = await request.get(
          `${playUpApiBase()}/competitions/${competitionId}/structure`,
        );
        const view = (await response.json()) as {
          stages: { status: string }[];
        };
        return view.stages.every(
          (stage) => stage.status !== 'Running' && stage.status !== 'Suspended',
        );
      })
      .toBe(true);

    await page.goto(
      `/competitions/${competitionId}/structure?stage=${shell.stageId}`,
    );
    await expect(page.getByRole('heading', { name: 'Tableau' })).toBeVisible();
    await expect(
      page.getByLabel('Contexte compétition').getByText('Terminé'),
    ).toBeVisible();
    await expect(
      page.locator('#main').getByText('Terminé', { exact: true }),
    ).toBeVisible();
    await expect(
      page.getByRole('button', { name: /clôturer la phase/i }),
    ).toHaveCount(0);
    await expect(page.locator('#main').getByText('En cours')).toHaveCount(0);
  });
});
