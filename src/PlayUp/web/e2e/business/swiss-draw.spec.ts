import { expect, test } from '@playwright/test';
import {
  ensureSwissDrawPending,
  ensureSwissTourOneHostFixture,
  expectSwissEntrySchematicSlots,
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

  test('Structure — entry pairs visible before materialize', async ({
    page,
    request,
  }) => {
    const { competitionId } = await ensureSwissTourOneHostFixture(request);
    await page.goto(`/competitions/${competitionId}/structure`);
    await expect(
      page.locator('.regulation-schematic--swiss-pairs'),
    ).toBeVisible();
    await expect(page.getByText(/Exempt/i)).toHaveCount(0);
  });
});
