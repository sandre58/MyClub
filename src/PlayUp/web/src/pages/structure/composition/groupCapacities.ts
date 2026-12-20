import type { SchematicCase, StructureStageHubSummary } from '../../../types';

const MINIMUM_GROUP_CAPACITY = 2;

export const MINIMUM_GROUP_INPUT_TEAMS = 4;

export function maxGroupCountForTeamInput(teamCount: number): number {
  return Math.max(2, Math.floor(teamCount / 2));
}

export function clampGroupCount(teamCount: number, groupCount: number): number {
  return Math.min(
    Math.max(2, groupCount),
    maxGroupCountForTeamInput(teamCount),
  );
}

export function defaultGroupInputTeamCount(
  maximumTeams?: number | null,
): number {
  const target = maximumTeams != null ? Math.min(8, maximumTeams) : 8;
  return Math.max(MINIMUM_GROUP_INPUT_TEAMS, target);
}

export function capacitiesMatchBalancedDistribution(
  capacities: readonly number[],
  totalTeams: number,
): boolean {
  const balanced = balancedGroupCapacities(totalTeams, capacities.length);
  if (balanced == null || capacities.length !== balanced.length) {
    return false;
  }
  return capacities.every((capacity, index) => capacity === balanced[index]);
}

/** Declared capacities in group order, or null when the hub has none. */
export function resolveGroupCapacities(
  stage: Pick<StructureStageHubSummary, 'groupCapacities'>,
): number[] | null {
  const capacities = stage.groupCapacities;
  if (capacities == null || capacities.length === 0) {
    return null;
  }
  if (capacities.some((capacity) => capacity < MINIMUM_GROUP_CAPACITY)) {
    return null;
  }
  return [...capacities];
}

export function sumGroupCapacities(
  capacities: readonly number[] | null | undefined,
): number | null {
  if (capacities == null || capacities.length === 0) {
    return null;
  }
  return capacities.reduce((sum, capacity) => sum + capacity, 0);
}

export function minGroupCapacity(
  capacities: readonly number[] | null | undefined,
): number | null {
  if (capacities == null || capacities.length === 0) {
    return null;
  }
  return Math.min(...capacities);
}

export function maxGroupCapacity(
  capacities: readonly number[] | null | undefined,
): number | null {
  if (capacities == null || capacities.length === 0) {
    return null;
  }
  return Math.max(...capacities);
}

export function uniformGroupCapacity(
  capacities: readonly number[] | null | undefined,
): number | null {
  if (capacities == null || capacities.length === 0) {
    return null;
  }
  const first = capacities[0]!;
  return capacities.every((capacity) => capacity === first) ? first : null;
}

export function hasHeterogeneousGroupCapacities(
  stage: Pick<
    StructureStageHubSummary,
    'groupCapacities' | 'hasHeterogeneousGroupCapacities'
  >,
): boolean {
  if (stage.hasHeterogeneousGroupCapacities === true) {
    return true;
  }
  const capacities = resolveGroupCapacities(stage);
  return capacities != null && uniformGroupCapacity(capacities) == null;
}

export function groupLetter(index: number): string {
  return index < 26 ? String.fromCharCode(65 + index) : `G${index + 1}`;
}

/** Spread between largest and smallest group capacity (`max − min`). */
export function groupCapacitySpread(
  capacities: readonly number[] | null | undefined,
): number | null {
  const min = minGroupCapacity(capacities);
  const max = maxGroupCapacity(capacities);
  if (min == null || max == null) {
    return null;
  }
  return max - min;
}

/** True when every group size differs by at most one place (`max − min ≤ 1`). */
export function isGroupCapacityBalanced(
  capacities: readonly number[] | null | undefined,
): boolean {
  const spread = groupCapacitySpread(capacities);
  return spread != null && spread <= 1;
}

/** True when `totalTeams` can be split across `groupCount` groups with at least 2 each. */
export function canBalanceGroupCapacities(
  totalTeams: number,
  groupCount: number,
): boolean {
  if (groupCount < 2 || totalTeams < MINIMUM_GROUP_CAPACITY * groupCount) {
    return false;
  }
  return true;
}

/**
 * Distributes `totalTeams` across `groupCount` groups as evenly as possible
 * (larger sizes first), with at least 2 places per group.
 */
export function balancedGroupCapacities(
  totalTeams: number,
  groupCount: number,
): number[] | null {
  if (!canBalanceGroupCapacities(totalTeams, groupCount)) {
    return null;
  }
  const base = Math.floor(totalTeams / groupCount);
  const remainder = totalTeams % groupCount;
  return Array.from({ length: groupCount }, (_, index) =>
    index < remainder ? base + 1 : base,
  );
}

export function hasSignificantGroupCapacitySpread(
  capacities: readonly number[] | null | undefined,
): boolean {
  const spread = groupCapacitySpread(capacities);
  return spread != null && spread >= 2;
}

/** Resize manual capacities when group count changes; added slots share the remaining total. */
export function resizeManualGroupCapacities(
  groupCount: number,
  current: readonly number[],
  targetTotal: number,
): number[] {
  const size = Math.max(2, groupCount);
  const kept = Array.from(
    { length: Math.min(size, current.length) },
    (_, index) =>
      Math.max(
        MINIMUM_GROUP_CAPACITY,
        current[index] ?? MINIMUM_GROUP_CAPACITY,
      ),
  );
  if (size <= kept.length) {
    return kept.slice(0, size);
  }
  const result = [...kept];
  let remaining =
    targetTotal -
    (sumGroupCapacities(kept) ?? MINIMUM_GROUP_CAPACITY * kept.length);
  const toAdd = size - kept.length;
  for (let added = 0; added < toAdd; added += 1) {
    const slotsLeft = toAdd - added;
    const capacity = Math.max(
      MINIMUM_GROUP_CAPACITY,
      Math.floor(remaining / slotsLeft),
    );
    result.push(capacity);
    remaining -= capacity;
  }
  return result;
}

export function resizeGroupCapacities(
  count: number,
  current: readonly number[],
  fill: number,
): number[] {
  const size = Math.max(2, count);
  const seed = Math.max(MINIMUM_GROUP_CAPACITY, fill);
  return Array.from({ length: size }, (_, index) => {
    const existing = current[index];
    return existing != null && existing >= MINIMUM_GROUP_CAPACITY
      ? existing
      : seed;
  });
}

function occupantId(place: SchematicCase): string | null {
  return place.entry?.entryId ?? place.assignment?.entryId ?? null;
}

/**
 * Declared seats of one group. Prefers schematic `formPosition.capacity`,
 * then non-excess seats so a full smaller group is not treated as excess.
 */
export function groupDeclaredCapacity(
  cases: readonly SchematicCase[],
  groupId: string,
): number {
  const seats = cases.filter(
    (place) =>
      place.formPosition.kind === 'GroupPlace' &&
      place.formPosition.groupId === groupId,
  );
  const declared = seats.find(
    (place) =>
      place.formPosition.capacity != null &&
      place.formPosition.capacity >= MINIMUM_GROUP_CAPACITY,
  )?.formPosition.capacity;
  if (declared != null) {
    return declared;
  }
  const regular = seats.filter((place) => place.excess !== true);
  return regular.length;
}

export function groupOccupiedCount(
  cases: readonly SchematicCase[],
  groupId: string,
): number {
  return cases.filter((place) => {
    if (place.formPosition.kind !== 'GroupPlace') return false;
    if (place.formPosition.groupId !== groupId) return false;
    return occupantId(place) != null;
  }).length;
}

export type QualificationGroupCapacity = {
  id: string;
  name: string;
  capacity: number;
};

export function qualificationRankMax(options: {
  sourceKind: string;
  groupId: string;
  groups: readonly QualificationGroupCapacity[];
}): number | null {
  const { sourceKind, groupId, groups } = options;
  if (groups.length === 0) {
    return null;
  }
  if (sourceKind === 'SingleGroup') {
    const group = groups.find((row) => row.id === groupId);
    return group != null && group.capacity >= MINIMUM_GROUP_CAPACITY
      ? group.capacity
      : minGroupCapacity(groups.map((row) => row.capacity));
  }
  if (sourceKind === 'EachGroup') {
    return minGroupCapacity(groups.map((row) => row.capacity));
  }
  if (sourceKind === 'AcrossGroups') {
    return maxGroupCapacity(groups.map((row) => row.capacity));
  }
  return null;
}

export function acrossGroupsEligibleCount(
  groups: readonly QualificationGroupCapacity[],
  position: number,
): number {
  return groups.filter((group) => group.capacity >= position).length;
}
