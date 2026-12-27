import type {
  MatchGenerationFormat,
  StructureFormatKind,
  StructureStageHubSummary,
} from '../../../types';
import {
  defaultCupRoundCount,
  isValidCupTreeShape,
} from '../../../model/structure/schematic/cupTreeShapeHelpers';
import {
  balancedGroupCapacities,
  capacitiesMatchBalancedDistribution,
  clampGroupCount,
  defaultGroupInputTeamCount,
  resizeManualGroupCapacities,
  resolveGroupCapacities,
  sumGroupCapacities,
  uniformGroupCapacity,
} from '../../../model/structure/composition/groupCapacities';

export type SkeletonFormState = {
  format: StructureFormatKind;
  groupInputTeamCount: number;
  groupCount: number;
  customizeGroupDistribution: boolean;
  groupCapacities: number[];
  bracketSize: number;
  swissRoundCount: number;
  swissTeamCount: number;
  matchGenerationFormat: MatchGenerationFormat;
  firstRoundConfrontations: number;
  cupRoundCount: number;
  thirdPlace: boolean;
  /** UI-only: blocks submit while custom first-round team count is odd or out of range. */
  cupFirstRoundTeamInputInvalid: boolean;
};

function groupsFromStage(stage: StructureStageHubSummary): {
  groupInputTeamCount: number;
  groupCount: number;
  customizeGroupDistribution: boolean;
  groupCapacities: number[];
} {
  const capacities = resolveGroupCapacities(stage);
  const groupCount = Math.max(2, capacities?.length || stage.groupCount || 2);
  const uniform = uniformGroupCapacity(capacities);
  const fallbackPerGroup = Math.max(2, uniform ?? capacities?.[0] ?? 2);
  const resolvedCapacities =
    capacities ?? Array.from({ length: groupCount }, () => fallbackPerGroup);
  const groupInputTeamCount =
    sumGroupCapacities(resolvedCapacities) ?? groupCount * fallbackPerGroup;
  const customizeGroupDistribution = !capacitiesMatchBalancedDistribution(
    resolvedCapacities,
    groupInputTeamCount,
  );
  return {
    groupInputTeamCount,
    groupCount,
    customizeGroupDistribution,
    groupCapacities: [...resolvedCapacities],
  };
}

export function defaultGroupsSkeletonFields(
  maximumTeams?: number | null,
): Pick<
  SkeletonFormState,
  | 'groupInputTeamCount'
  | 'groupCount'
  | 'customizeGroupDistribution'
  | 'groupCapacities'
> {
  const groupInputTeamCount = defaultGroupInputTeamCount(maximumTeams);
  const groupCount = 2;
  const customizeGroupDistribution = false;
  const groupCapacities = balancedGroupCapacities(
    groupInputTeamCount,
    groupCount,
  ) ?? [4, 4];
  return {
    groupInputTeamCount,
    groupCount,
    customizeGroupDistribution,
    groupCapacities,
  };
}

/** Prefill for « Modifier la structure » from hub stage summary. */
export function skeletonFromStage(
  stage: StructureStageHubSummary,
  matchGenerationFormat: MatchGenerationFormat | null | undefined,
): SkeletonFormState {
  const kind = (stage.formatKind ?? 'Championship') as StructureFormatKind;
  const bracketSize = Math.max(2, stage.slotCount || 4);
  const groups =
    kind === 'Groups' ? groupsFromStage(stage) : defaultGroupsSkeletonFields();
  const base: SkeletonFormState = {
    ...defaultSkeletonForm(kind),
    ...groups,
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
  maximumTeams?: number | null,
): SkeletonFormState {
  const firstRoundConfrontations = 8;
  const groups = defaultGroupsSkeletonFields(maximumTeams);
  return {
    format,
    ...groups,
    bracketSize: 4,
    swissRoundCount: 3,
    swissTeamCount: 8,
    matchGenerationFormat: 'SingleRoundRobin',
    firstRoundConfrontations,
    cupRoundCount: defaultCupRoundCount(firstRoundConfrontations),
    thirdPlace: false,
    cupFirstRoundTeamInputInvalid: false,
  };
}

export function isPowerOfTwo(value: number): boolean {
  return value > 0 && (value & (value - 1)) === 0;
}

export function skeletonGroupCapacities(state: SkeletonFormState): number[] {
  if (state.format !== 'Groups') {
    return [];
  }
  if (!state.customizeGroupDistribution) {
    return (
      balancedGroupCapacities(state.groupInputTeamCount, state.groupCount) ?? []
    );
  }
  return resizeManualGroupCapacities(
    state.groupCount,
    state.groupCapacities,
    state.groupInputTeamCount,
  );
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

  const groups = state.format === 'Groups';
  const capacities = groups ? skeletonGroupCapacities(state) : [];
  const uniform = groups ? uniformGroupCapacity(capacities) : null;

  return {
    groupCount: groups ? state.groupCount : null,
    participantsPerGroup: groups && uniform != null ? uniform : null,
    groupCapacities: groups && uniform == null ? capacities : null,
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
    case 'Groups': {
      if (state.groupCount < 2) {
        return false;
      }
      const capacities = skeletonGroupCapacities(state);
      if (
        capacities.length !== state.groupCount ||
        capacities.some((capacity) => capacity < 2)
      ) {
        return false;
      }
      if (state.customizeGroupDistribution) {
        return sumGroupCapacities(capacities) === state.groupInputTeamCount;
      }
      return (
        balancedGroupCapacities(state.groupInputTeamCount, state.groupCount) !=
        null
      );
    }
    case 'Cup':
      if (state.cupFirstRoundTeamInputInvalid) {
        return false;
      }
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

export function skeletonCapacitiesEqual(
  left: SkeletonFormState,
  right: SkeletonFormState,
): boolean {
  const a = skeletonGroupCapacities(left);
  const b = skeletonGroupCapacities(right);
  return a.length === b.length && a.every((value, index) => value === b[index]);
}

export function skeletonGroupsConfigEqual(
  left: SkeletonFormState,
  right: SkeletonFormState,
): boolean {
  return (
    left.groupInputTeamCount === right.groupInputTeamCount &&
    left.groupCount === right.groupCount &&
    skeletonCapacitiesEqual(left, right)
  );
}

export function applyGroupInputTeamCount(
  state: SkeletonFormState,
  teamCount: number,
): SkeletonFormState {
  const groupInputTeamCount = Math.max(4, teamCount);
  const groupCount = clampGroupCount(groupInputTeamCount, state.groupCount);
  const next: SkeletonFormState = {
    ...state,
    groupInputTeamCount,
    groupCount,
  };
  if (!state.customizeGroupDistribution) {
    const balanced = balancedGroupCapacities(groupInputTeamCount, groupCount);
    return {
      ...next,
      groupCapacities: balanced ?? next.groupCapacities,
    };
  }
  return {
    ...next,
    groupCapacities: resizeManualGroupCapacities(
      groupCount,
      state.groupCapacities,
      groupInputTeamCount,
    ),
  };
}

export function applyGroupCount(
  state: SkeletonFormState,
  groupCount: number,
): SkeletonFormState {
  const nextCount = clampGroupCount(state.groupInputTeamCount, groupCount ?? 2);
  const next: SkeletonFormState = { ...state, groupCount: nextCount };
  if (!state.customizeGroupDistribution) {
    const balanced = balancedGroupCapacities(
      state.groupInputTeamCount,
      nextCount,
    );
    return {
      ...next,
      groupCapacities: balanced ?? next.groupCapacities,
    };
  }
  return {
    ...next,
    groupCapacities: resizeManualGroupCapacities(
      nextCount,
      state.groupCapacities,
      state.groupInputTeamCount,
    ),
  };
}

export function applyCustomizeGroupDistribution(
  state: SkeletonFormState,
  customizeGroupDistribution: boolean,
): SkeletonFormState {
  if (!customizeGroupDistribution) {
    const balanced = balancedGroupCapacities(
      state.groupInputTeamCount,
      state.groupCount,
    );
    return {
      ...state,
      customizeGroupDistribution: false,
      groupCapacities: balanced ?? state.groupCapacities,
    };
  }
  const balanced =
    balancedGroupCapacities(state.groupInputTeamCount, state.groupCount) ??
    skeletonGroupCapacities(state);
  return {
    ...state,
    customizeGroupDistribution: true,
    groupCapacities: [...balanced],
  };
}

export function applyManualGroupCapacity(
  state: SkeletonFormState,
  index: number,
  capacity: number,
): SkeletonFormState {
  const next = resizeManualGroupCapacities(
    state.groupCount,
    state.groupCapacities,
    state.groupInputTeamCount,
  );
  next[index] = Math.max(2, capacity);
  return {
    ...state,
    customizeGroupDistribution: true,
    groupCapacities: next,
  };
}

export function applyAutomaticGroupDistribution(
  state: SkeletonFormState,
): SkeletonFormState {
  const balanced = balancedGroupCapacities(
    state.groupInputTeamCount,
    state.groupCount,
  );
  if (!balanced) {
    return state;
  }
  return {
    ...state,
    customizeGroupDistribution: true,
    groupCapacities: [...balanced],
  };
}
