import type { TFunction } from 'i18next';
import { DEFAULT_LOCALE } from '../../i18n/config';
import { resultTypeLabel } from '../../i18n/enumLabels';
import { toIntlLocale } from '../../i18n/intlLocale';
import { resolveCupRoundLabelForMatch } from '../../model/structure/schematic/cupRoundDisplayLabel';
import type { MatchSummary, StageRound } from '../../types';

/**
 * Sporting context from the Match Read — never rebuilds matchday/round rules.
 */
/** Structure hub is only needed when matches carry a round id (cup rounds, not matchdays). */
export function matchHubNeedsStructureForCupLabels(
  matches: readonly Pick<MatchSummary, 'roundId'>[],
): boolean {
  return matches.some((match) => Boolean(match.roundId?.trim()));
}

export function matchSportingContext(
  match: MatchSummary,
  t: TFunction<'matches'>,
  matchdayKey: 'list.matchday' | 'stageList.matchday' = 'list.matchday',
  stage?: { rounds: readonly StageRound[] } | null,
  tStructure?: TFunction<'structure'>,
): string | null {
  if (tStructure) {
    const cupLabel = resolveCupRoundLabelForMatch(match, stage, tStructure);
    if (cupLabel) {
      return cupLabel;
    }
  }

  if (match.roundName?.trim()) {
    return match.roundName.trim();
  }
  if (match.matchdayNumber != null) {
    return t(matchdayKey, { number: match.matchdayNumber });
  }
  return null;
}

/** Kickoff display from Read scheduledAt (ISO). */
export function formatMatchKickoff(
  scheduledAt: string | null | undefined,
  language: string = DEFAULT_LOCALE,
): string | null {
  if (!scheduledAt) {
    return null;
  }
  const date = new Date(scheduledAt);
  if (Number.isNaN(date.getTime())) {
    return null;
  }
  return new Intl.DateTimeFormat(toIntlLocale(language), {
    dateStyle: 'medium',
    timeStyle: 'short',
  }).format(date);
}

/** Date and time parts for Match Hero meta band. */
export function formatKickoffParts(
  scheduledAt: string | null | undefined,
  language: string = DEFAULT_LOCALE,
): {
  date: string | null;
  time: string | null;
} {
  if (!scheduledAt) {
    return { date: null, time: null };
  }
  const date = new Date(scheduledAt);
  if (Number.isNaN(date.getTime())) {
    return { date: null, time: null };
  }
  const locale = toIntlLocale(language);
  return {
    date: new Intl.DateTimeFormat(locale, { dateStyle: 'medium' }).format(date),
    time: new Intl.DateTimeFormat(locale, { timeStyle: 'short' }).format(date),
  };
}

export function matchScheduledLabel(
  match: MatchSummary,
  language: string = DEFAULT_LOCALE,
): string | null {
  return formatMatchKickoff(match.scheduledAt, language);
}

/** Result type label from Read — null when Domain has no result. */
export function matchResultTypeLabel(match: MatchSummary): string | null {
  return match.resultType ? resultTypeLabel(match.resultType) : null;
}
