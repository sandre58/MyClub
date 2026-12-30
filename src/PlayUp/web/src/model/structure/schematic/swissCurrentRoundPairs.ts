import type { MatchSummary, SchematicCase } from '../../../types';

export type SwissCurrentRoundPairs = {
  currentRoundNumber: number;
  pairs: ReadonlyArray<readonly [SchematicCase, SchematicCase]>;
  bye: SchematicCase | null;
};

function schematicCaseEntryId(place: SchematicCase): string | null {
  const id = place.assignment?.entryId ?? place.entry?.entryId ?? null;
  return id?.trim() ? id : null;
}

function unorderedPairKey(entryA: string, entryB: string): string {
  return entryA < entryB ? `${entryA}\0${entryB}` : `${entryB}\0${entryA}`;
}

/**
 * Groups Swiss schematic places by current-round confrontations from stage matches.
 * Returns null when data cannot be shown safely as pair cards.
 */
export function swissCurrentRoundPairs(
  cases: readonly SchematicCase[],
  matches: readonly MatchSummary[],
): SwissCurrentRoundPairs | null {
  if (matches.length === 0) {
    return null;
  }

  const matchdayNumbers = matches
    .map((match) => match.matchdayNumber)
    .filter(
      (value): value is number => value != null && Number.isFinite(value),
    );
  if (matchdayNumbers.length === 0) {
    return null;
  }
  const currentRoundNumber = Math.max(...matchdayNumbers);

  const roundMatches = matches.filter(
    (match) => match.matchdayNumber === currentRoundNumber,
  );
  if (roundMatches.length === 0) {
    return null;
  }

  const entryToCase = new Map<string, SchematicCase>();
  const phaseEntryIds = new Set<string>();
  for (const place of cases) {
    const entryId = schematicCaseEntryId(place);
    if (!entryId) {
      continue;
    }
    entryToCase.set(entryId, place);
    phaseEntryIds.add(entryId);
  }

  const pairs: [SchematicCase, SchematicCase][] = [];
  const seenPairKeys = new Set<string>();
  const entriesInPairings = new Set<string>();

  for (const match of roundMatches) {
    const homeId = match.home.entryId?.trim() ?? '';
    const awayId = match.away.entryId?.trim() ?? '';
    if (!homeId || !awayId) {
      return null;
    }
    if (!phaseEntryIds.has(homeId) || !phaseEntryIds.has(awayId)) {
      return null;
    }

    const pairKey = unorderedPairKey(homeId, awayId);
    if (seenPairKeys.has(pairKey)) {
      continue;
    }
    seenPairKeys.add(pairKey);

    if (entriesInPairings.has(homeId) || entriesInPairings.has(awayId)) {
      return null;
    }

    const homeCase = entryToCase.get(homeId);
    const awayCase = entryToCase.get(awayId);
    if (!homeCase || !awayCase) {
      return null;
    }

    entriesInPairings.add(homeId);
    entriesInPairings.add(awayId);
    pairs.push([homeCase, awayCase]);
  }

  // A withdrawn team is no longer paired: missing from the round is not a bye.
  const withoutMatch = [...phaseEntryIds].filter(
    (entryId) =>
      !entriesInPairings.has(entryId) &&
      entryToCase.get(entryId)?.entry?.status !== 'Withdrawn',
  );
  if (withoutMatch.length > 1) {
    return null;
  }

  let bye: SchematicCase | null = null;
  if (withoutMatch.length === 1) {
    const byeCase = entryToCase.get(withoutMatch[0]!);
    if (!byeCase) {
      return null;
    }
    bye = byeCase;
  }

  return { currentRoundNumber, pairs, bye };
}
