import { expect, test, type APIRequestContext } from '@playwright/test';
import {
  applyCupTwoLegJourneyProgression,
  createCupTwoLegJourneyShell,
  playUpApiBase,
  prepareCupTwoLegJourneyForPlay,
  readFinalSlotSEntryName,
} from './hostSeed';

async function undecidedTies(
  request: APIRequestContext,
  competitionId: string,
): Promise<string[]> {
  const response = await request.get(
    `${playUpApiBase()}/competitions/${competitionId}/attention`,
  );
  expect(response.ok()).toBe(true);
  const body = (await response.json()) as {
    items: { source: string; targetId: string }[];
  };
  return body.items
    .filter((item) => item.source === 'TieUndecided')
    .map((item) => item.targetId);
}

/**
 * Host + PostgreSQL E2E — a level cup tie is settled, then corrected, from the match page.
 */
test.describe('Play’Up business (Host + PostgreSQL)', () => {
  test('Coupe aller-retour — départage et correction depuis la fiche match', async ({
    page,
    request,
  }) => {
    const shell = await createCupTwoLegJourneyShell(request);
    const cup = await prepareCupTwoLegJourneyForPlay(request, shell);
    const firstLeg = await request.post(
      `${playUpApiBase()}/matches/${cup.p1Leg1MatchId}/finish`,
      { data: { type: 'Played', homeGoals: 1, awayGoals: 0 } },
    );
    expect(firstLeg.ok()).toBe(true);

    const goals = (name: string) => page.getByLabel(`${name} — résultat`);
    const kicks = (name: string) => page.getByLabel(`${name} — tirs au but`);

    // Level on aggregate, finished without a shootout: reported as undecided.
    await page.goto(`/matches/${cup.p1Leg2MatchId}`);
    await goals(cup.leg2HomeName).fill('1');
    await goals(cup.leg2AwayName).fill('0');
    await page.getByRole('switch', { name: 'Prolongation jouée' }).click();
    await expect(kicks(cup.leg2HomeName)).toBeVisible();
    await page.getByRole('button', { name: 'Terminer le match' }).click();
    await expect(
      page.getByRole('button', { name: 'Corriger le résultat' }),
    ).toBeVisible();
    expect(await undecidedTies(request, cup.competitionId)).toEqual([
      cup.p1Leg2MatchId,
    ]);

    // The correction adds the shootout: the tie has a winner who advances.
    await page.getByRole('button', { name: 'Corriger le résultat' }).click();
    await kicks(cup.leg2HomeName).fill('5');
    await kicks(cup.leg2AwayName).fill('4');
    await page
      .getByRole('button', { name: 'Enregistrer la correction' })
      .click();
    await expect(page.getByText(/Tirs au but 5\s*–\s*4/).first()).toBeVisible();
    expect(await undecidedTies(request, cup.competitionId)).toEqual([]);

    await applyCupTwoLegJourneyProgression(request, cup.semiStageId);
    expect(await readFinalSlotSEntryName(request, cup.finalStageId)).toBe(
      cup.leg2HomeName,
    );
  });
});
