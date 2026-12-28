import type { StageBracketPair } from '../../../types';
import { THIRD_PLACE_ROUND_NUMBER } from '../schematic/cupTreeShapeHelpers';

/**
 * Pairs a progression intent expands over: on a cup tree, the pairs owned by
 * its round; otherwise every pair (Domain ProgressionPathExpander).
 */
export function progressionSourcePairs(
  bracketPairs: readonly StageBracketPair[],
  hasCupShape: boolean,
  cupTreeRoundNumber: number | null | undefined,
): readonly StageBracketPair[] {
  if (!hasCupShape) {
    return bracketPairs;
  }
  return bracketPairs.filter((pair) =>
    pair.isThirdPlace
      ? cupTreeRoundNumber === THIRD_PLACE_ROUND_NUMBER
      : cupTreeRoundNumber === pair.roundNumber,
  );
}
