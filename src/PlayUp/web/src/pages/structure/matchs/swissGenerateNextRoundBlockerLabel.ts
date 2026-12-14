import type { TFunction } from 'i18next';

/** Server Swiss GenerateNextRound / preview blocker codes → organizer copy. */
export function swissGenerateNextRoundBlockerLabel(
  t: TFunction<'enums'>,
  code: string,
): string {
  return t(`attentionSource.${code}`, { defaultValue: code });
}
