// Mirrors Domain CupShape — halving prefix competitive rounds on cup trees.
// Max confrontations: MyClub.PlayUp.Domain/Stages/CupShape.MaxFirstRoundConfrontations.

export const MIN_FIRST_ROUND_CONFRONTATIONS = 1;
/** Wire + domain cap (CupShape.Create); quick preset tiles stop at 32 but Custom is not capped lower than this. */
export const MAX_FIRST_ROUND_CONFRONTATIONS = 128;

export const CUP_FIRST_ROUND_QUICK_TILES = [2, 4, 8, 16, 32] as const;

export function firstRoundTeamCount(firstRoundConfrontations: number): number {
  return firstRoundConfrontations * 2;
}

export function isQuickFirstRoundConfrontations(value: number): boolean {
  return (CUP_FIRST_ROUND_QUICK_TILES as readonly number[]).includes(value);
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

function confrontationsAtCompetitiveRound(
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
