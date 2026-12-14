import type { TFunction } from 'i18next';

import type { StageDraw, StageDrawSwissCasePlacement } from '../../../types';
import type { SlotConfrontationRow, SlotConfrontationSide } from './drawUi';

const BYE_CASE_KEY = 'BYE';

/**
 * Mirrors {@link SwissDrawCaseKey.EnumerateForEntryCount} on the server.
 */
export function enumerateSwissCaseKeys(entryCount: number): string[] {
  const safeCount = Math.max(0, Math.floor(entryCount));
  if (safeCount === 0) {
    return [];
  }
  const matchCount = Math.floor(safeCount / 2);
  const keys: string[] = [];
  for (let index = 1; index <= matchCount; index += 1) {
    keys.push(`M${index}-H`, `M${index}-A`);
  }
  if (safeCount % 2 === 1) {
    keys.push(BYE_CASE_KEY);
  }
  return keys;
}

export function swissCaseLabelKey(caseKey: string): string {
  const normalized = caseKey.trim().toUpperCase();
  if (normalized === BYE_CASE_KEY) {
    return 'swissDraw.case.bye';
  }
  const match = /^M(\d+)-(H|A)$/.exec(normalized);
  if (!match) {
    return 'swissDraw.case.unknown';
  }
  const side = match[2] === 'H' ? 'home' : 'away';
  return side === 'home'
    ? 'swissDraw.case.matchHome'
    : 'swissDraw.case.matchAway';
}

export function formatSwissCaseLabel(
  t: TFunction<'draw'>,
  caseKey: string,
  matchIndex?: number,
): string {
  const key = swissCaseLabelKey(caseKey);
  if (
    key === 'swissDraw.case.matchHome' ||
    key === 'swissDraw.case.matchAway'
  ) {
    const index =
      matchIndex ??
      Number.parseInt(
        /^M(\d+)-/.exec(caseKey.trim().toUpperCase())?.[1] ?? '0',
        10,
      );
    return t(key, { match: index });
  }
  return t(key);
}

function placementByKey(
  placements: readonly StageDrawSwissCasePlacement[],
): Map<string, StageDrawSwissCasePlacement> {
  const map = new Map<string, StageDrawSwissCasePlacement>();
  for (const placement of placements) {
    map.set(placement.caseKey.trim().toUpperCase(), placement);
  }
  return map;
}

function sideFromPlacement(
  caseKey: string,
  placement: StageDrawSwissCasePlacement | undefined,
  unknownEntry: string,
  emptyLabel: string,
  caseLabel: string,
): SlotConfrontationSide {
  const entryId = placement?.entryId ?? '';
  const displayName = placement?.entryId
    ? placement.displayName?.trim() || unknownEntry
    : emptyLabel;
  return {
    slotKey: caseKey,
    entryId,
    displayName,
    shortName: placement?.shortName,
    logoMediaId: placement?.logoMediaId,
    primaryColor: placement?.primaryColor,
    muted: !placement?.entryId,
    ariaLabel: `${caseLabel} · ${displayName}`,
  };
}

export type SwissDrawGridProjection = {
  rows: SlotConfrontationRow[];
  unpaired: SlotConfrontationSide[];
};

/**
 * Projects Swiss case assignments to confrontation rows (M{n}-H / M{n}-A) plus BYE.
 */
export function projectSwissDrawToGrid(
  entryCount: number,
  placements: readonly StageDrawSwissCasePlacement[],
  labels: {
    t: TFunction<'draw'>;
    unknownEntry: string;
    emptyCase: string;
  },
): SwissDrawGridProjection {
  const byKey = placementByKey(placements);
  const caseKeys = enumerateSwissCaseKeys(entryCount);
  const rows: SlotConfrontationRow[] = [];
  const unpaired: SlotConfrontationSide[] = [];

  for (let index = 0; index < caseKeys.length; index += 1) {
    const caseKey = caseKeys[index]!;
    if (caseKey === BYE_CASE_KEY) {
      const caseLabel = formatSwissCaseLabel(labels.t, caseKey);
      unpaired.push(
        sideFromPlacement(
          caseKey,
          byKey.get(caseKey),
          labels.unknownEntry,
          labels.emptyCase,
          caseLabel,
        ),
      );
      continue;
    }

    if (!caseKey.endsWith('-H')) {
      continue;
    }
    const matchIndex = Number.parseInt(
      /^M(\d+)-H$/.exec(caseKey)?.[1] ?? '0',
      10,
    );
    const awayKey = `M${matchIndex}-A`;
    const homeLabel = formatSwissCaseLabel(labels.t, caseKey, matchIndex);
    const awayLabel = formatSwissCaseLabel(labels.t, awayKey, matchIndex);
    const rowKey = labels.t('swissDraw.matchRowKey', { match: matchIndex });
    rows.push({
      key: rowKey,
      sideA: sideFromPlacement(
        caseKey,
        byKey.get(caseKey),
        labels.unknownEntry,
        labels.emptyCase,
        homeLabel,
      ),
      sideB: sideFromPlacement(
        awayKey,
        byKey.get(awayKey),
        labels.unknownEntry,
        labels.emptyCase,
        awayLabel,
      ),
    });
  }

  return { rows, unpaired };
}

export function swissDrawCasesForManualPick(
  entryCount: number,
  placements: readonly StageDrawSwissCasePlacement[],
  t: TFunction<'draw'>,
): { caseKey: string; label: string; entryId: string | null }[] {
  const byKey = placementByKey(placements);
  return enumerateSwissCaseKeys(entryCount).map((caseKey) => ({
    caseKey,
    label: formatSwissCaseLabel(t, caseKey),
    entryId: byKey.get(caseKey)?.entryId ?? null,
  }));
}

export function findSwissEntryCaseKey(
  placements: readonly StageDrawSwissCasePlacement[],
  entryId: string,
): string | null {
  const normalized = entryId.trim();
  for (const placement of placements) {
    if (placement.entryId === normalized) {
      return placement.caseKey;
    }
  }
  return null;
}

export function activeSwissDrawShowsGrid(draw: StageDraw | null): boolean {
  return (
    draw != null &&
    draw.kind === 'Swiss' &&
    draw.resolutionState === 'Resolved' &&
    (draw.swissCasePlacements?.length ?? 0) > 0
  );
}
