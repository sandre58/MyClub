import type { StructureStageHubSummary } from '../../../types';
import {
  resolveGroupCapacities,
  uniformGroupCapacity,
} from './groupCapacities';

/**
 * Places N for Qual / Prog destination tiles only.
 * A fed Championship has as many places as it receives: no meter.
 */
export function resolveDestinationMeterCapacity(
  stage: StructureStageHubSummary,
): number | null {
  if (
    stage.formatKind === 'Championship' &&
    stage.isRootComposition === false
  ) {
    return null;
  }

  return resolvePlacesN(stage);
}

/** Places N of a saved phase. Null when the Host does not know it. */
export function resolvePlacesN(stage: StructureStageHubSummary): number | null {
  const places = stage.compositionCapacity;
  return places != null && places > 0 ? places : null;
}

/**
 * Shared places per group when every group has the same capacity.
 * Heterogeneous or unknown capacities return null.
 */
export function resolvePlacesPerGroup(
  stage: StructureStageHubSummary,
): number | null {
  return uniformGroupCapacity(resolveGroupCapacities(stage));
}
