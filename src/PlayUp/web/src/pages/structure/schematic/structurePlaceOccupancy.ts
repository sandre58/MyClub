import type { SchematicCase, StructureFormatKind } from '../../../types';
import { isSchematicPlacePlaceable } from './schematicPlaceable';

function caseHasResolvedTeam(place: SchematicCase): boolean {
  return Boolean(
    place.entry?.entryId?.trim() || place.assignment?.entryId?.trim(),
  );
}

/** Place holds a team, draw slot, or Qual/Prog construction (matches schematic chrome). */
function casePlaceIsOccupied(place: SchematicCase): boolean {
  if (caseHasResolvedTeam(place)) {
    return true;
  }
  return Boolean(place.feedOrigin?.kind);
}

function countCupPlaceableOccupied(cases: readonly SchematicCase[]): number {
  return cases.filter(
    (c) =>
      c.formPosition.kind === 'CupSlot' &&
      isSchematicPlacePlaceable(c) &&
      casePlaceIsOccupied(c),
  ).length;
}

function countGroupPlacesOccupied(cases: readonly SchematicCase[]): number {
  return cases.filter(
    (c) => c.formPosition.kind === 'GroupPlace' && casePlaceIsOccupied(c),
  ).length;
}

/**
 * Occupied places vs Places N from schematic (placeable cup slots for Cup).
 * Returns null when capacity is unknown; caller should gate on schematic success.
 */
export function countSchematicOccupiedPlaces(
  cases: readonly SchematicCase[],
  formatKind: StructureFormatKind | null | undefined,
  placesN: number | null,
): number | null {
  if (placesN == null || placesN <= 0) {
    return null;
  }
  if (formatKind === 'Cup') {
    return countCupPlaceableOccupied(cases);
  }
  if (formatKind === 'Groups') {
    return countGroupPlacesOccupied(cases);
  }
  if (formatKind === 'Championship' || formatKind === 'Swiss') {
    return cases.filter(
      (c) => c.formPosition.kind === 'RosterPlace' && casePlaceIsOccupied(c),
    ).length;
  }
  return null;
}
