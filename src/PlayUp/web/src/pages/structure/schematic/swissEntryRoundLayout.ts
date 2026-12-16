import type { SchematicCase, SchematicConnection } from '../../../types';

export const SWISS_EXEMPT_ROUND_NAME = 'Exempt';

export type SwissEntryRoundLayout = {
  pairs: ReadonlyArray<readonly [SchematicCase, SchematicCase]>;
  exempt: SchematicCase | null;
};

function caseBySlotKey(
  cases: readonly SchematicCase[],
): Map<string, SchematicCase> {
  const map = new Map<string, SchematicCase>();
  for (const place of cases) {
    if (place.formPosition.kind !== 'CupSlot') {
      continue;
    }
    const key = place.formPosition.slotKey?.trim();
    if (key) {
      map.set(key, place);
    }
  }
  return map;
}

function isSwissExemptCase(place: SchematicCase): boolean {
  if (place.formPosition.kind !== 'CupSlot') {
    return false;
  }
  return place.formPosition.roundName === SWISS_EXEMPT_ROUND_NAME;
}

/**
 * Entry-round confrontations from schematic connections (Swiss tour 1).
 * Orphan slot (Exempt) is the unpaired case when N is odd.
 */
export function swissEntryRoundLayout(
  cases: readonly SchematicCase[],
  connections: readonly SchematicConnection[],
): SwissEntryRoundLayout | null {
  if (cases.length === 0) {
    return null;
  }
  const bySlot = caseBySlotKey(cases);
  if (bySlot.size === 0) {
    return null;
  }

  const pairs: Array<readonly [SchematicCase, SchematicCase]> = [];
  for (const connection of connections) {
    const slotA = connection.slotAKey?.trim();
    const slotB = connection.slotBKey?.trim();
    if (!slotA || !slotB) {
      continue;
    }
    const left = bySlot.get(slotA);
    const right = bySlot.get(slotB);
    if (!left || !right) {
      continue;
    }
    pairs.push([left, right]);
  }

  if (pairs.length === 0 && connections.length > 0) {
    return null;
  }

  const exempt =
    cases.find((place) => isSwissExemptCase(place)) ??
    cases.find(
      (place) =>
        place.formPosition.kind === 'CupSlot' &&
        place.formPosition.side == null &&
        !pairs.some(
          ([a, b]) =>
            a.formPosition.slotKey === place.formPosition.slotKey ||
            b.formPosition.slotKey === place.formPosition.slotKey,
        ),
    ) ??
    null;

  if (pairs.length === 0 && exempt == null) {
    return null;
  }

  return { pairs, exempt };
}
