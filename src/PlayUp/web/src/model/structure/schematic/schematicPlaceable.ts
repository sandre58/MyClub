import type { SchematicCase } from '../../../types';

/** Server `placeable`: omitted or true = placeable; false = not. */
export function isSchematicPlacePlaceable(place: SchematicCase): boolean {
  return place.placeable !== false;
}

export function filterPlaceableCupSchematicCases(
  cases: readonly SchematicCase[],
): SchematicCase[] {
  return cases.filter(
    (place) =>
      place.formPosition.kind === 'CupSlot' &&
      Boolean(place.formPosition.slotKey?.trim()) &&
      isSchematicPlacePlaceable(place),
  );
}
