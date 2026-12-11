import type {
  SwissNextRoundPreviewPair,
  SwissNextRoundPreviewStanding,
} from '../../../types';
import type {
  SlotConfrontationRow,
  SlotConfrontationSide,
} from '../draw/drawUi';

function standingsIndex(
  standings: readonly SwissNextRoundPreviewStanding[] | undefined,
): Map<string, SwissNextRoundPreviewStanding> {
  const map = new Map<string, SwissNextRoundPreviewStanding>();
  if (!standings) {
    return map;
  }
  for (const line of standings) {
    map.set(line.entryId, line);
  }
  return map;
}

function attachStanding(
  side: SlotConfrontationSide,
  byEntry: Map<string, SwissNextRoundPreviewStanding>,
  standingAccessibleSuffix: (rank: number, points: number) => string,
): SlotConfrontationSide {
  const line = byEntry.get(side.entryId);
  if (!line) {
    return side;
  }
  const standingText = standingAccessibleSuffix(line.rank, line.points);
  return {
    ...side,
    standing: { rank: line.rank, points: line.points },
    ariaLabel: `${side.displayName}, ${standingText}`,
  };
}

/** Maps Swiss preview pairs to draw-slot grid rows (same product as draw dialog). */
export function swissPreviewPairsToDrawRows(
  pairs: readonly SwissNextRoundPreviewPair[],
  unknownEntry: string,
  standings?: readonly SwissNextRoundPreviewStanding[],
  standingAccessibleSuffix?: (rank: number, points: number) => string,
): SlotConfrontationRow[] {
  const byEntry = standingsIndex(standings);

  return pairs.map((pair, index) => {
    const sideA: SlotConfrontationSide = {
      slotKey: 'H',
      entryId: pair.homeEntryId,
      displayName: pair.homeDisplayName?.trim() || unknownEntry,
    };
    const sideB: SlotConfrontationSide = {
      slotKey: 'A',
      entryId: pair.awayEntryId,
      displayName: pair.awayDisplayName?.trim() || unknownEntry,
    };
    return {
      key: String(index + 1),
      sideA:
        standings && standingAccessibleSuffix
          ? attachStanding(sideA, byEntry, standingAccessibleSuffix)
          : sideA,
      sideB:
        standings && standingAccessibleSuffix
          ? attachStanding(sideB, byEntry, standingAccessibleSuffix)
          : sideB,
    };
  });
}
