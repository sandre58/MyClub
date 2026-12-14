import type { TFunction } from 'i18next';

/** Localized rank only (FR 3ᵉ / EN #3) for Swiss preview confrontation rows. */
export function formatSwissPreviewRankLabel(
  t: TFunction<'structure'>,
  rank: number,
): string {
  return t('fiche.swissNextRoundPreview.standingRank', { rank });
}

/** Localized rank · points line for Swiss next-round preview (FR 3ᵉ · 6 pts / EN #3 · 6 pts). */
export function formatSwissPreviewStandingLabel(
  t: TFunction<'structure'>,
  rank: number,
  points: number,
): string {
  const rankDisplay = t('fiche.swissNextRoundPreview.standingRank', { rank });
  const pointsDisplay = t('fiche.swissNextRoundPreview.standingPoints', {
    count: points,
  });
  return t('fiche.swissNextRoundPreview.standingMark', {
    rankDisplay,
    pointsDisplay,
  });
}
