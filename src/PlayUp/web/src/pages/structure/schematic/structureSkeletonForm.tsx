import type {
  MatchGenerationFormat,
  StructureFormatKind,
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
  matchGenerationFormat: MatchGenerationFormat;
  firstRoundConfrontations: number;
  cupRoundCount: number;
  thirdPlace: boolean;
};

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
      return state.swissRoundCount >= 1;
    default:
      return false;
  }
}
