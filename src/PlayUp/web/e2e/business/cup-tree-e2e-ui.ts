import { expect, type Page } from '@playwright/test';

import type { StructureStageHubRow } from './hostSeed';

function roundDisplayName(
  round: NonNullable<StructureStageHubRow['cupTreeRounds']>[number],
): string {
  return round.name?.trim() || `Tour ${round.cupTreeRoundNumber}`;
}

function joinFrenchCreatableRoundNames(names: string[]): string {
  if (names.length <= 1) {
    return names[0] ?? '';
  }
  if (names.length === 2) {
    return `${names[0]} et ${names[1]}`;
  }
  return names.join(', ');
}

function parallelMaterializeCompanionRoundNames(
  stage: StructureStageHubRow,
  primaryCupTreeRoundNumber: number,
): string[] {
  const rounds = stage.cupTreeRounds ?? [];
  return rounds
    .filter(
      (row) =>
        row.cupTreeRoundNumber !== primaryCupTreeRoundNumber &&
        row.materializeCommandEnabled === true &&
        (row.materializeEligibleCount ?? 0) > 0,
    )
    .map((row) => roundDisplayName(row));
}

function creatableRoundHasMaterializedMatches(
  stage: StructureStageHubRow,
  materialize: NonNullable<StructureStageHubRow['materialize']>,
): boolean {
  const rounds = stage.cupTreeRounds ?? [];
  if (rounds.length === 0) {
    return materialize.materializedCount > 0;
  }
  const creatableNumber = materialize.creatableRoundCupTreeRoundNumber;
  const primary =
    creatableNumber == null
      ? rounds.length === 1
        ? rounds[0]
        : null
      : rounds.find((row) => row.cupTreeRoundNumber === creatableNumber);
  if (primary == null) {
    return false;
  }
  return (primary.materializedMatchSlotCount ?? 0) > 0;
}

function resolveCreatableRoundNames(
  stage: StructureStageHubRow,
  materialize: NonNullable<StructureStageHubRow['materialize']>,
): string {
  const rounds = stage.cupTreeRounds ?? [];
  const creatableNumber = materialize.creatableRoundCupTreeRoundNumber;
  const primary =
    creatableNumber == null
      ? null
      : rounds.find((row) => row.cupTreeRoundNumber === creatableNumber);

  const names: string[] = [];
  if (primary) {
    names.push(roundDisplayName(primary));
    for (const companion of parallelMaterializeCompanionRoundNames(
      stage,
      primary.cupTreeRoundNumber,
    )) {
      if (!names.includes(companion)) {
        names.push(companion);
      }
    }
  } else if (rounds.length === 1) {
    names.push(roundDisplayName(rounds[0]!));
  }

  return names.length > 0
    ? joinFrenchCreatableRoundNames(names)
    : 'Tour principal';
}

/** French accessible name for the next cup materialize CTA (matches SPA copy). */
export function expectedCupMaterializeButtonLabel(
  stage: StructureStageHubRow,
): string {
  const materialize = stage.materialize;
  if (stage.formatKind !== 'Cup' || !materialize) {
    const complete = materialize?.labelVariant === 'complete';
    return complete ? 'Compléter les matchs' : 'Créer les matchs';
  }

  const rounds = stage.cupTreeRounds ?? [];
  const complete = creatableRoundHasMaterializedMatches(stage, materialize);
  const label = complete ? 'Compléter les matchs' : 'Créer des matchs';
  const multiRound = rounds.length > 1;
  if (!multiRound) {
    return label;
  }
  const roundNames = resolveCreatableRoundNames(stage, materialize);
  return `${label}, ${roundNames}`;
}

export async function clickCupMaterializeButtonInMatchesTile(
  page: Page,
  expectedButtonLabel: string,
): Promise<void> {
  const matches = page.getByRole('region', { name: 'Matchs' });
  const materialize = matches.getByRole('button', {
    name: expectedButtonLabel,
    exact: true,
  });
  await expect(materialize).toBeVisible();
  await expect(materialize).toBeEnabled();
  const materializeResponse = page.waitForResponse(
    (response) =>
      response.request().method() === 'POST' &&
      response.url().includes('/matches/materialize-from-slots'),
  );
  await materialize.click();
  const dialog = page.getByRole('dialog');
  if (await dialog.isVisible({ timeout: 3_000 }).catch(() => false)) {
    const confirm = dialog.getByRole('button', {
      name: expectedButtonLabel,
      exact: true,
    });
    await confirm.click();
    await expect(dialog).toBeHidden();
  }
  const response = await materializeResponse;
  expect(response.ok()).toBeTruthy();
}

export async function dismissToastIfVisible(
  page: Page,
  text: string | RegExp,
): Promise<void> {
  const toast = page.getByRole('status').filter({ hasText: text });
  if (await toast.isVisible().catch(() => false)) {
    await toast.getByRole('button', { name: 'Fermer', exact: true }).click();
  }
}

export async function openAddPhaseDialog(
  page: Page,
  phaseName: string,
): Promise<void> {
  await page.getByRole('button', { name: 'Ajouter une phase' }).click();
  const dialog = page.getByRole('dialog', { name: 'Nouvelle phase' });
  await expect(dialog).toBeVisible();
  await dialog.getByLabel(/Nom de la phase/i).fill(phaseName);
  await dialog.getByRole('checkbox', { name: /Coupe/i }).click();
  return;
}

/** Picks a quick tile by first-round confrontation count (wire field); UI shows team count. */
export async function selectConfrontationTile(
  page: Page,
  confrontations: number,
): Promise<void> {
  const teams = confrontations * 2;
  const dialog = page.getByRole('dialog');
  await dialog
    .getByRole('radio', {
      name: new RegExp(`${teams} · ${confrontations} confrontations`),
    })
    .click();
}

/** Custom first round; `confrontations` is the API value (teams = 2×). */
export async function selectCustomConfrontations(
  page: Page,
  confrontations: number,
): Promise<void> {
  const dialog = page.getByRole('dialog');
  await dialog.getByRole('radio', { name: 'Personnalisé' }).click();
  const input = dialog.locator('.structure-cup-shape__custom-option input');
  await input.fill(String(confrontations * 2));
  await input.blur();
}

export async function expectCupMiniSchematicInDialog(
  page: Page,
): Promise<void> {
  const dialog = page.getByRole('dialog');
  await expect(
    dialog.getByRole('img', { name: 'Aperçu du tableau par tours' }),
  ).toBeVisible();
}

export async function selectRoundCountTile(
  page: Page,
  roundCount: number,
): Promise<void> {
  const dialog = page.getByRole('dialog');
  const radiogroup = dialog.getByRole('radiogroup', {
    name: 'Nombre de tours',
  });
  await radiogroup.getByRole('radio', { name: String(roundCount) }).click();
}

export async function setThirdPlace(
  page: Page,
  enabled: boolean,
): Promise<void> {
  const toggle = page
    .getByRole('dialog')
    .getByRole('switch', { name: 'Petite finale' });
  const checked = await toggle.isChecked();
  if (checked !== enabled) {
    await toggle.click();
  }
}

export async function submitAddPhaseDialog(page: Page): Promise<void> {
  const dialog = page.getByRole('dialog', { name: 'Nouvelle phase' });
  await dialog.getByRole('button', { name: 'Créer la phase' }).click();
  await expect(dialog).toBeHidden();
}

export async function clickCreateMatchesInMatchesTile(
  page: Page,
): Promise<void> {
  const matches = page.getByRole('region', { name: 'Matchs' });
  const create = matches
    .getByRole('button', {
      name: /^(Créer des matchs|Compléter les matchs|Créer les matchs)(,|$)/,
    })
    .first();
  await expect(create).toBeEnabled();
  const materializeResponse = page.waitForResponse(
    (response) =>
      response.request().method() === 'POST' &&
      response.url().includes('/matches/materialize-from-slots'),
  );
  await create.click();
  const dialog = page.getByRole('dialog');
  if (await dialog.isVisible({ timeout: 3_000 }).catch(() => false)) {
    const confirm = dialog
      .getByRole('button', {
        name: /^(Créer des matchs|Compléter les matchs|Créer les matchs)(,|$)/,
      })
      .first();
    await confirm.click();
    await expect(dialog).toBeHidden();
  }
  const response = await materializeResponse;
  expect(response.ok()).toBeTruthy();
}

export async function setStageDefaultTwoLegs(page: Page): Promise<void> {
  const confrontationPanel = page.locator('#tile-confrontation');
  await confrontationPanel.getByRole('button', { name: /Modifier/i }).click();
  const dialog = page.getByRole('dialog', {
    name: /Format de confrontation/,
  });
  await expect(dialog).toBeVisible();
  await dialog
    .getByRole('radiogroup', { name: 'Nombre de manches' })
    .getByRole('radio', { name: '2 manches' })
    .click();
  for (const label of [
    'Prolongations de confrontation',
    'Tirs au but de confrontation',
  ]) {
    const sw = dialog.getByRole('switch', { name: label });
    if (!(await sw.isChecked())) {
      await sw.click();
    }
  }
  await dialog
    .getByRole('button', { name: 'Enregistrer', exact: true })
    .click();
  await dismissToastIfVisible(page, 'Format de confrontation enregistré');
  await expect(dialog).toBeHidden();
}

export async function overrideRoundSingleLeg(
  page: Page,
  roundTabName: string,
): Promise<void> {
  const confrontationPanel = page.locator('#tile-confrontation');
  await confrontationPanel.getByRole('button', { name: /Modifier/i }).click();
  const dialog = page.getByRole('dialog', {
    name: /Format de confrontation/,
  });
  await dialog.getByRole('button', { name: roundTabName, exact: true }).click();
  const overrideSwitch = dialog.getByRole('switch', {
    name: 'Surcharger ce tour',
  });
  if (!(await overrideSwitch.isChecked())) {
    await overrideSwitch.click();
  }
  await dialog
    .getByRole('radiogroup', { name: 'Nombre de manches' })
    .getByRole('radio', { name: '1 manche' })
    .click();
  await dialog
    .getByRole('button', { name: 'Enregistrer', exact: true })
    .click();
  await dismissToastIfVisible(page, 'Format de confrontation enregistré');
  await expect(dialog).toBeHidden();
}

export async function applyProgressionFromOverview(page: Page): Promise<void> {
  await expect(
    page.getByRole('link', { name: /Progression en attente/i }),
  ).toBeVisible();
  const applyProgression = page.waitForResponse(
    (response) =>
      response.request().method() === 'POST' &&
      response.url().includes('/apply-progression') &&
      response.status() === 204,
  );
  await page.getByRole('button', { name: 'Appliquer la progression' }).click();
  await applyProgression;
}

export async function scrollSchematicToEnd(page: Page): Promise<void> {
  const scroll = page.locator('.schematic-cup-fit--scroll');
  if ((await scroll.count()) === 0) {
    return;
  }
  await scroll.evaluate((el) => {
    el.scrollLeft = el.scrollWidth;
  });
}

export async function expectSchematicCupRounds(
  page: Page,
  roundCount: number,
): Promise<void> {
  await expect(page.locator('.schematic-cup__round')).toHaveCount(roundCount);
}
