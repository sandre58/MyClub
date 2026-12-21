// Mirrors Domain CupShape — halving prefix competitive rounds on cup trees.
// Max confrontations: MyClub.PlayUp.Domain/Stages/CupShape.MaxFirstRoundConfrontations.

export const MIN_FIRST_ROUND_CONFRONTATIONS = 1;
/** Wire + domain cap (CupShape.Create); quick preset tiles stop at 64 teams but Custom is not capped lower than this. */
export const MAX_FIRST_ROUND_CONFRONTATIONS = 128;

export const MIN_FIRST_ROUND_TEAM_COUNT = MIN_FIRST_ROUND_CONFRONTATIONS * 2;
export const MAX_FIRST_ROUND_TEAM_COUNT = MAX_FIRST_ROUND_CONFRONTATIONS * 2;

export const CUP_FIRST_ROUND_QUICK_TEAM_TILES = [4, 8, 16, 32, 64] as const;

export function firstRoundTeamCount(firstRoundConfrontations: number): number {
  return firstRoundConfrontations * 2;
}

export function teamCountToFirstRoundConfrontations(teamCount: number): number {
  return teamCount / 2;
}

export function isQuickFirstRoundTeamCount(teamCount: number): boolean {
  return (CUP_FIRST_ROUND_QUICK_TEAM_TILES as readonly number[]).includes(
    teamCount,
  );
}

export function isQuickFirstRoundConfrontations(
  firstRoundConfrontations: number,
): boolean {
  return isQuickFirstRoundTeamCount(
    firstRoundTeamCount(firstRoundConfrontations),
  );
}

export function maxFirstRoundTeamCount(
  competitionMaximumTeams?: number | null,
): number {
  return competitionMaximumTeams != null
    ? Math.min(MAX_FIRST_ROUND_TEAM_COUNT, competitionMaximumTeams)
    : MAX_FIRST_ROUND_TEAM_COUNT;
}

export function isValidFirstRoundTeamCount(
  teamCount: number,
  competitionMaximumTeams?: number | null,
): boolean {
  if (!Number.isFinite(teamCount) || teamCount < MIN_FIRST_ROUND_TEAM_COUNT) {
    return false;
  }
  if (teamCount % 2 !== 0) {
    return false;
  }
  if (teamCount > maxFirstRoundTeamCount(competitionMaximumTeams)) {
    return false;
  }
  const confrontations = teamCountToFirstRoundConfrontations(teamCount);
  return (
    confrontations >= MIN_FIRST_ROUND_CONFRONTATIONS &&
    confrontations <= MAX_FIRST_ROUND_CONFRONTATIONS
  );
}

/** Named knockout labels (Finale, 1/2, …) when the configured rounds end in a one-match final. */
export function cupMiniSchematicUsesNamedRoundLabels(
  firstRoundConfrontations: number,
  roundCount: number,
): boolean {
  if (roundCount < 2) {
    return false;
  }
  return (
    confrontationsAtCompetitiveRound(firstRoundConfrontations, roundCount) === 1
  );
}
export const THIRD_PLACE_ROUND_NUMBER = 0;

export function computeMaxCompetitiveRoundCount(
  firstRoundConfrontations: number,
): number {
  let count = 0;
  let confrontations = firstRoundConfrontations;
  while (confrontations >= 1) {
    count += 1;
    if (confrontations === 1) {
      break;
    }
    if (confrontations % 2 !== 0) {
      break;
    }
    confrontations /= 2;
  }
  return count;
}

export function confrontationsAtCompetitiveRound(
  firstRoundConfrontations: number,
  roundNumber: number,
): number {
  let confrontations = firstRoundConfrontations;
  for (let index = 2; index <= roundNumber; index += 1) {
    confrontations /= 2;
  }
  return confrontations;
}

export function thirdPlaceIsAvailable(
  firstRoundConfrontations: number,
  roundCount: number,
): boolean {
  if (roundCount < 2) {
    return false;
  }
  return (
    confrontationsAtCompetitiveRound(firstRoundConfrontations, roundCount) ===
      1 &&
    confrontationsAtCompetitiveRound(
      firstRoundConfrontations,
      roundCount - 1,
    ) === 2
  );
}

export function defaultCupRoundCount(firstRoundConfrontations: number): number {
  return computeMaxCompetitiveRoundCount(firstRoundConfrontations);
}

export function cupRoundCountOptions(
  firstRoundConfrontations: number,
): number[] {
  const max = computeMaxCompetitiveRoundCount(firstRoundConfrontations);
  return Array.from({ length: max }, (_, i) => i + 1);
}

/** Preview chain labels — confrontations per competitive round (1-based). */
export function cupRoundPreviewChain(
  firstRoundConfrontations: number,
  roundCount: number,
): number[] {
  return Array.from({ length: roundCount }, (_, i) =>
    confrontationsAtCompetitiveRound(firstRoundConfrontations, i + 1),
  );
}

export function isValidCupTreeShape(
  firstRoundConfrontations: number,
  roundCount: number,
  thirdPlace: boolean,
): boolean {
  if (
    firstRoundConfrontations < MIN_FIRST_ROUND_CONFRONTATIONS ||
    firstRoundConfrontations > MAX_FIRST_ROUND_CONFRONTATIONS
  ) {
    return false;
  }
  const max = computeMaxCompetitiveRoundCount(firstRoundConfrontations);
  if (roundCount < 1 || roundCount > max) {
    return false;
  }
  if (
    thirdPlace &&
    !thirdPlaceIsAvailable(firstRoundConfrontations, roundCount)
  ) {
    return false;
  }
  return true;
}
