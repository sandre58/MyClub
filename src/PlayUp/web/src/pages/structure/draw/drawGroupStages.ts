import type { StageDraw, StageGroupOverview } from '../../../types';
import { sumGroupCapacities } from '../composition/groupCapacities';

function declaredGroupCapacity(
  group: StageGroupOverview,
  index: number,
  hubCapacities: readonly number[] | null,
): number | undefined {
  if (group.capacity != null && group.capacity > 0) {
    return group.capacity;
  }
  const hub = hubCapacities?.[index];
  return hub != null && hub > 0 ? hub : undefined;
}

export function drawGroupSeatCapacity(
  groups: readonly StageGroupOverview[],
  hubCapacities: readonly number[] | null,
): number | null {
  if (groups.length > 0) {
    return groups.reduce((sum, group, index) => {
      const capacity = declaredGroupCapacity(group, index, hubCapacities);
      return sum + (capacity ?? group.entryIds.length);
    }, 0);
  }
  return sumGroupCapacities(hubCapacities);
}

export function drawStageGroups(
  groups: readonly StageGroupOverview[],
  hubCapacities: readonly number[] | null,
  placements: StageDraw['groupPlacements'],
): { id: string; name: string; capacity?: number }[] {
  if (groups.length > 0) {
    return groups.map((group, index) => ({
      id: group.id,
      name: group.name,
      capacity: declaredGroupCapacity(group, index, hubCapacities),
    }));
  }
  const byId = new Map<string, string>();
  for (const placement of placements ?? []) {
    if (!byId.has(placement.groupId)) {
      byId.set(placement.groupId, placement.groupDisplayName ?? '');
    }
  }
  return [...byId.entries()]
    .sort((left, right) =>
      left[1].localeCompare(right[1], undefined, { sensitivity: 'base' }),
    )
    .map(([id, name], index) => ({
      id,
      name,
      capacity: hubCapacities?.[index],
    }));
}
