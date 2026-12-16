import type {
  MatchGenerationFormat,
  StructureFormatKind,
  StructureStageHubSummary,
} from '../../../types';
import {
  defaultCupRoundCount,
  isValidCupTreeShape,
} from './cupTreeShapeHelpers';

export type SkeletonFormState = {
  format: StructureFormatKind;
  groupCount: number;
  participantsPerGroup: number;
  bracketSize: number;
  swissRoundCount: number;
  swissTeamCount: number;
  matchGenerationFormat: MatchGenerationFormat;
  firstRoundConfrontations: number;
  cupRoundCount: number;
  thirdPlace: boolean;
};

/** Prefill for « Modifier la structure » from hub stage summary. */
export function skeletonFromStage(
  stage: StructureStageHubSummary,
  matchGenerationFormat: MatchGenerationFormat | null | undefined,
): SkeletonFormState {
  const kind = (stage.formatKind ?? 'Championship') as StructureFormatKind;
  const bracketSize = Math.max(2, stage.slotCount || 4);
  const base: SkeletonFormState = {
    ...defaultSkeletonForm(kind),
    groupCount: Math.max(2, stage.groupCount || 2),
    participantsPerGroup: Math.max(2, stage.placesPerGroup || 2),
    bracketSize,
    swissRoundCount: Math.max(1, stage.swissRoundCount || 3),
    swissTeamCount: Math.max(
      2,
      stage.compositionCapacity ?? stage.slotCount ?? 8,
    ),
    matchGenerationFormat: matchGenerationFormat ?? 'SingleRoundRobin',
  };
  if (stage.cupShape) {
    return {
      ...base,
      firstRoundConfrontations: stage.cupShape.firstRoundConfrontations,
      cupRoundCount: stage.cupShape.roundCount,
      thirdPlace: stage.cupShape.thirdPlace,
    };
  }
  if (kind === 'Cup') {
    const entryRoundConfrontations = stage.cupEntryRoundConfrontationCount;
    const firstRoundConfrontations =
      entryRoundConfrontations != null && entryRoundConfrontations > 0
        ? entryRoundConfrontations
        : Math.max(1, Math.floor(bracketSize / 2));
    return {
      ...base,
      format: 'Cup',
      firstRoundConfrontations,
      cupRoundCount: 1,
      thirdPlace: false,
    };
  }
  return base;
}

export function defaultSkeletonForm(
  format: StructureFormatKind = 'Championship',
): SkeletonFormState {
  const firstRoundConfrontations = 8;
  return {
    format,
    groupCount: 2,
    participantsPerGroup: 2,
    bracketSize: 4,
    swissRoundCount: 3,
    swissTeamCount: 8,
    matchGenerationFormat: 'SingleRoundRobin',
    firstRoundConfrontations,
    cupRoundCount: defaultCupRoundCount(firstRoundConfrontations),
    thirdPlace: false,
  };
}

export function isPowerOfTwo(value: number): boolean {
  return value > 0 && (value & (value - 1)) === 0;
}

export function skeletonPayload(state: SkeletonFormState) {
  const cupTree =
    state.format === 'Cup'
      ? {
          firstRoundConfrontations: state.firstRoundConfrontations,
          roundCount: state.cupRoundCount,
          thirdPlace: state.thirdPlace,
          bracketSize: null,
        }
      : {
          firstRoundConfrontations: null,
          roundCount: null,
          thirdPlace: null,
          bracketSize: null,
        };

  return {
    groupCount: state.format === 'Groups' ? state.groupCount : null,
    participantsPerGroup:
      state.format === 'Groups' ? state.participantsPerGroup : null,
    ...cupTree,
    swissRoundCount: state.format === 'Swiss' ? state.swissRoundCount : null,
    swissTeamCount: state.format === 'Swiss' ? state.swissTeamCount : null,
    matchGenerationFormat:
      state.format === 'Championship' || state.format === 'Groups'
        ? state.matchGenerationFormat
        : null,
  };
}

export function skeletonStepValid(state: SkeletonFormState): boolean {
  switch (state.format) {
    case 'Championship':
      return true;
    case 'Groups':
      return state.groupCount >= 2 && state.participantsPerGroup >= 2;
    case 'Cup':
      return isValidCupTreeShape(
        state.firstRoundConfrontations,
        state.cupRoundCount,
        state.thirdPlace,
      );
    case 'Swiss':
      return state.swissRoundCount >= 1 && state.swissTeamCount >= 2;
    default:
      return false;
  }
}
