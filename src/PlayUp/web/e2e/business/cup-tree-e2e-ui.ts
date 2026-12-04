import { expect, type Page } from '@playwright/test';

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

export async function selectConfrontationTile(
  page: Page,
  confrontations: number,
): Promise<void> {
  const dialog = page.getByRole('dialog');
  await dialog
    .getByRole('radio', {
      name: new RegExp(`${confrontations} · ${confrontations * 2} équipes`),
    })
    .click();
}

export async function selectCustomConfrontations(
  page: Page,
  confrontations: number,
): Promise<void> {
  const dialog = page.getByRole('dialog');
  await dialog.getByRole('radio', { name: 'Personnalisé' }).click();
  const input = dialog.locator('.structure-cup-shape__custom-option input');
  await input.fill(String(confrontations));
  await input.blur();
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
    .getByRole('button', { name: 'Créer les matchs', exact: true })
    .or(
      matches.getByRole('button', {
        name: 'Compléter les matchs',
        exact: true,
      }),
    );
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
      .getByRole('button', { name: 'Créer les matchs', exact: true })
      .or(
        dialog.getByRole('button', {
          name: 'Compléter les matchs',
          exact: true,
        }),
      );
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
  await dialog
    .getByRole('button', { name: new RegExp(roundTabName, 'i') })
    .click();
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

export async function finishMatchWithScore(
  page: Page,
  homeName: string,
  awayName: string,
  homeGoals: string,
  awayGoals: string,
): Promise<void> {
  await page.getByRole('button', { name: 'Démarrer le match' }).click();
  await expect(page.getByText('En direct')).toBeVisible();
  await page
    .getByLabel(new RegExp(`${homeName} — résultat`, 'i'))
    .fill(homeGoals);
  await page
    .getByLabel(new RegExp(`${awayName} — résultat`, 'i'))
    .fill(awayGoals);
  await page.getByRole('button', { name: 'Terminer le match' }).click();
  await expect(page.getByText('Terminé')).toBeVisible();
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
