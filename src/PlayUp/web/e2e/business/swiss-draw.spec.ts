import { expect, test } from '@playwright/test';
import { applyCupPartialDrawAfterDirectAssignment } from './cup-partial-redo-helpers';
import {
  assignStageSlotEntry,
  cancelNonCancelledDraws,
  ensureCupCompositionDrawPending,
  ensureStageSlotDrawPending,
  ensureSwissDrawPending,
  ensureSwissFiveTeamHostFixture,
  ensureSwissTourOneHostFixture,
  expectSwissEntrySchematicSlots,
  findCupCompositionCompleteCompetition,
  getPrimaryStageId,
  playUpApiBase,
  prepareCompetitionAndStageReady,
  runCupSlotDrawPublishAndApply,
} from './hostSeed';

test.describe('Play’Up business (Host + PostgreSQL) — Swiss tour 1 draw', () => {
  test.describe.configure({ mode: 'serial' });

  test.beforeEach(async ({ request }) => {
    await ensureSwissDrawPending(request);
  });

  test('API — schematic exposes CupSlot cases and entry connections', async ({
    request,
  }) => {
    const { stageId } = await ensureSwissTourOneHostFixture(request);
    await expectSwissEntrySchematicSlots(request, stageId);
  });

  test('Draw — Slot kind publish and apply (Swiss Ready)', async ({
    request,
  }) => {
    const { stageId } = await ensureSwissDrawPending(request);
    await runCupSlotDrawPublishAndApply(request, stageId);
  });

  test('Structure — N=8 entry pairs visible before materialize', async ({
    page,
    request,
  }) => {
    const { competitionId } = await ensureSwissTourOneHostFixture(request);
    await page.goto(`/competitions/${competitionId}/structure`);
    await expect(
      page.locator('.regulation-schematic--swiss-pairs'),
    ).toBeVisible();
    await expect(page.getByText(/^Exempt$/i)).toHaveCount(0);
  });

  test('Structure — N=5 shows 2 confrontations and Exempt label', async ({
    page,
    request,
  }) => {
    const { competitionId, stageId } =
      await ensureSwissFiveTeamHostFixture(request);
    await cancelNonCancelledDraws(request, stageId);
    await prepareCompetitionAndStageReady(request, competitionId, stageId);
    await page.goto(`/competitions/${competitionId}/structure`);
    await expect(page.getByText(/^Exempt$/i)).toBeVisible();
    await expect(
      page.locator('.regulation-schematic--swiss-pairs'),
    ).toBeVisible();
  });

  test('Draw — fenêtre, lancement brouillon et application (Swiss N=8)', async ({
    page,
    request,
  }) => {
    const { competitionId } = await ensureSwissDrawPending(request);
    const stageId = await getPrimaryStageId(request, competitionId);
    await prepareCompetitionAndStageReady(request, competitionId, stageId);
    await page.goto(`/competitions/${competitionId}/structure`);

    await page
      .getByRole('button', { name: 'Lancer le tirage', exact: true })
      .click();

    const dialog = page.getByRole('dialog', { name: /Exécutions de tirage/ });
    await expect(dialog).toBeVisible();
    await dialog
      .getByRole('button', { name: 'Lancer le tirage', exact: true })
      .click();

    const created = page
      .getByRole('status')
      .filter({ hasText: 'Nouvelle exécution créée.' });
    await expect(created).toBeVisible();
    await created.getByRole('button', { name: 'Fermer', exact: true }).click();

    await dialog
      .getByRole('button', { name: 'Valider le tirage', exact: true })
      .click();

    await expect(dialog.getByRole('list', { name: 'Résultat' })).toBeVisible();
    await expect(
      dialog.getByRole('listitem', { name: /vs/ }).first(),
    ).toBeVisible();

    const published = page
      .getByRole('status')
      .filter({ hasText: 'Tirage publié et appliqué.' });
    await expect(published).toBeVisible();
    await published
      .getByRole('button', { name: 'Fermer', exact: true })
      .click();

    await expect(dialog).toBeHidden();
    await expect(
      page.getByText('Un tirage au sort a été appliqué pour cette phase.'),
    ).toBeVisible();
  });

  test('Draw — placement manuel au clavier puis Compléter (partial)', async ({
    page,
    request,
  }) => {
    const { competitionId, stageId } =
      await ensureSwissFiveTeamHostFixture(request);
    await prepareCompetitionAndStageReady(request, competitionId, stageId);
    await ensureStageSlotDrawPending(request, stageId);

    const overviewRes = await request.get(
      `${playUpApiBase()}/stages/${stageId}`,
    );
    const overview = (await overviewRes.json()) as {
      slots: { slotKey: string; entryId: string | null }[];
    };
    const freeSlots = overview.slots.filter((s) => s.entryId == null);
    const placedIds = new Set(
      overview.slots.map((s) => s.entryId).filter(Boolean) as string[],
    );
    const structureRes = await request.get(
      `${playUpApiBase()}/competitions/${competitionId}/structure`,
    );
    const structure = (await structureRes.json()) as {
      participants: { entries: { entryId: string; displayName: string }[] };
    };
    const manualEntry = structure.participants.entries.find(
      (e) => !placedIds.has(e.entryId),
    );
    const manualSlot = freeSlots[0];
    if (!manualEntry || !manualSlot) {
      throw new Error('Need a vacant slot and free composition entry');
    }
    await assignStageSlotEntry(
      request,
      stageId,
      manualSlot.slotKey,
      manualEntry.entryId,
    );

    await page.goto(`/competitions/${competitionId}/structure`);
    const viewDraw = page.getByRole('button', {
      name: 'Voir le tirage',
      exact: true,
    });
    if (await viewDraw.isVisible()) {
      await viewDraw.click();
    } else {
      await page
        .getByRole('button', { name: 'Lancer le tirage', exact: true })
        .click();
    }

    const dialog = page.getByRole('dialog', { name: /Exécutions de tirage/ });
    await expect(dialog).toBeVisible();
    await dialog
      .getByRole('button', { name: 'Lancer le tirage', exact: true })
      .click();
    const created = page
      .getByRole('status')
      .filter({ hasText: 'Nouvelle exécution créée.' });
    await expect(created).toBeVisible();
    await created.getByRole('button', { name: 'Fermer', exact: true }).click();
    await expect(
      dialog.getByRole('listitem', { name: /Déjà placée/i }).first(),
    ).toBeVisible();
    await dialog
      .getByRole('button', { name: 'Valider le tirage', exact: true })
      .click();
    await expect(dialog).toBeHidden();

    await expect(
      page.getByText('Un tirage au sort a été appliqué pour cette phase.'),
    ).toBeVisible();
  });

  test('Matchs — créer tour 1, démarrage bloqué puis phase En cours', async ({
    page,
    request,
  }) => {
    const { competitionId, stageId } = await ensureSwissDrawPending(request);
    await prepareCompetitionAndStageReady(request, competitionId, stageId);
    await runCupSlotDrawPublishAndApply(request, stageId);

    await page.goto(`/competitions/${competitionId}/structure`);
    const start = page.getByRole('button', { name: /Démarrer la phase/i });
    await expect(start).toBeDisabled();
    const matches = page.getByRole('region', { name: 'Matchs' });
    await matches
      .getByRole('button', { name: 'Créer les matchs', exact: true })
      .click();
    await expect(
      matches.getByText('Tous les matchs prévus sont créés.'),
    ).toBeVisible({ timeout: 15_000 });

    await expect(start).toBeEnabled();
    await start.click();
    await expect(page.getByText(/En cours/i).first()).toBeVisible({
      timeout: 15_000,
    });
    const removeRound = page.getByRole('button', {
      name: /Retirer le dernier tour/i,
    });
    await expect(removeRound).toBeVisible();
    await expect(removeRound).toBeDisabled();
    await removeRound.hover();
    await expect(
      page
        .getByRole('tooltip')
        .getByText(
          /Annuler le démarrage \(retour à Prête\), puis retirer le tour/i,
        ),
    ).toBeVisible();
  });
});

test.describe('Play’Up business — entry-round partial draw (Coupe et Swiss)', () => {
  test.describe.configure({ mode: 'serial' });

  const formats = [
    {
      label: 'Coupe',
      competition: async (
        request: import('@playwright/test').APIRequestContext,
      ) => findCupCompositionCompleteCompetition(request),
      partialSetup: applyCupPartialDrawAfterDirectAssignment,
    },
    {
      label: 'Swiss',
      competition: async (
        request: import('@playwright/test').APIRequestContext,
      ) => {
        const { competitionId } = await ensureSwissFiveTeamHostFixture(request);
        const stageId = await getPrimaryStageId(request, competitionId);
        await prepareCompetitionAndStageReady(request, competitionId, stageId);
        await ensureStageSlotDrawPending(request, stageId);
        return { id: competitionId };
      },
      partialSetup: async (
        request: import('@playwright/test').APIRequestContext,
        competitionId: string,
      ) => applyCupPartialDrawAfterDirectAssignment(request, competitionId),
    },
  ] as const;

  for (const format of formats) {
    test(`Draw — partial garde le placement manuel (${format.label})`, async ({
      page,
      request,
    }) => {
      const competition = await format.competition(request);
      if (format.label === 'Coupe') {
        await ensureCupCompositionDrawPending(request);
      } else {
        await ensureStageSlotDrawPending(
          request,
          await getPrimaryStageId(request, competition.id),
        );
      }
      const { stageId } = await format.partialSetup(request, competition.id);

      await page.goto(`/competitions/${competition.id}/structure`);
      await page
        .getByRole('button', { name: 'Voir le tirage', exact: true })
        .click();
      const dialog = page.getByRole('dialog', {
        name: /Exécutions de tirage/,
      });
      await expect(dialog).toBeVisible();
      await expect(
        dialog.getByRole('listitem', { name: /Déjà placée/i }).first(),
      ).toBeVisible();

      const overview = await request.get(
        `${playUpApiBase()}/stages/${stageId}`,
      );
      const before = (await overview.json()) as {
        slots: { slotKey: string; entryId: string | null }[];
      };
      const manualPlaced = before.slots.filter((s) => s.entryId != null).length;
      expect(manualPlaced).toBeGreaterThan(0);
    });
  }
});
