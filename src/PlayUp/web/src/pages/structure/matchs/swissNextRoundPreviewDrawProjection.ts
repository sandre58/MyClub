import type { SwissNextRoundPreviewPair } from '../../../types';
import type { SlotConfrontationRow } from '../draw/drawUi';

/** Maps Swiss preview pairs to draw-slot grid rows (same product as draw dialog). */
export function swissPreviewPairsToDrawRows(
  pairs: readonly SwissNextRoundPreviewPair[],
  unknownEntry: string,
): SlotConfrontationRow[] {
  return pairs.map((pair, index) => ({
    key: String(index + 1),
    sideA: {
      slotKey: 'H',
      entryId: pair.homeEntryId,
      displayName: pair.homeDisplayName?.trim() || unknownEntry,
    },
    sideB: {
      slotKey: 'A',
      entryId: pair.awayEntryId,
      displayName: pair.awayDisplayName?.trim() || unknownEntry,
    },
  }));
}
