import { expect, test } from '@playwright/test';
import {
  ensureSwissDrawPending,
  expectSwissEntrySchematicSlots,
  findSwissReadyCompetition,
  getPrimaryStageId,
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
    const competition = await findSwissReadyCompetition(request);
    const stageId = await getPrimaryStageId(request, competition.id);
    await expectSwissEntrySchematicSlots(request, stageId);
  });

  test('Draw — Slot kind publish and apply (Swiss Ready)', async ({
    request,
  }) => {
    const competition = await findSwissReadyCompetition(request);
    const stageId = await getPrimaryStageId(request, competition.id);
    await runCupSlotDrawPublishAndApply(request, stageId);
  });

  test('Structure — entry pairs visible before materialize', async ({
    page,
    request,
  }) => {
    const competition = await findSwissReadyCompetition(request);
    await page.goto(`/competitions/${competition.id}/structure`);
    await expect(
      page.locator('.regulation-schematic--swiss-pairs'),
    ).toBeVisible();
    await expect(page.getByText(/Exempt/i)).toHaveCount(0);
  });
});
