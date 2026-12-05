import type { SchematicCase, SchematicConnection } from '../../../types';
import type { CupColumnMetrics } from './cupSchematicColumnGeometry';
import {
  type CupThirdPlaceLayout,
  resolveThirdPlaceSlotCenter,
} from './cupSchematicThirdPlace';

/** Clearance between a slot box edge and where bracket wires start or end. */
export const CUP_SLOT_WIRE_INSET = 6;

export function cupSlotWireStartX(col: number, m: CupColumnMetrics): number {
  return cupSlotRightX(col, m) + CUP_SLOT_WIRE_INSET;
}

/** Full-density horizontal exit leg (includes destination 6px inset). */
export const CUP_PAIR_EXIT_WIRE_LENGTH_FULL = 14;

/** Scales the exit leg with column gap so crest and compact stay proportional. */
export function cupPairExitWireLength(m: CupColumnMetrics): number {
  return Math.round((CUP_PAIR_EXIT_WIRE_LENGTH_FULL * m.colGap) / 88);
}

/** Horizontal exit from a pair junction (trophy lane when `terminalTrophy`). */
export function cupPairWireExitEndX(
  col: number,
  lastCol: number,
  m: CupColumnMetrics,
  terminalTrophy: boolean,
): number {
  if (terminalTrophy) {
    return cupTerminalWireEndX(lastCol, m);
  }
  return cupSlotLeftX(col + 1, m) - CUP_SLOT_WIRE_INSET;
}

/**
 * Junction vertical between pairs — close to the next column so the exit leg
 * matches {@link cupPairExitWireLength}. Trophy terminals keep a centered junction.
 */
export function cupPairJunctionX(
  col: number,
  lastCol: number,
  m: CupColumnMetrics,
  terminalTrophy: boolean,
): number {
  if (terminalTrophy) {
    return cupSlotRightX(col, m) + m.colGap / 2;
  }
  return cupPairWireExitEndX(col, lastCol, m, false) - cupPairExitWireLength(m);
}

export function cupPairExitWireSpan(
  col: number,
  lastCol: number,
  m: CupColumnMetrics,
  terminalTrophy: boolean,
): number {
  const exitEnd = cupPairWireExitEndX(col, lastCol, m, terminalTrophy);
  return exitEnd - cupPairJunctionX(col, lastCol, m, terminalTrophy);
}

/** Gap between the pair junction bar and the right edge of the pair ordinal label. */
export const CUP_PAIR_ORDINAL_JUNCTION_MARGIN = 4;

/** Pair ordinal anchor (textAnchor `end`) sits just left of the junction vertical. */
export function cupPairOrdinalLeftOfJunctionX(
  junctionX: number,
  margin = CUP_PAIR_ORDINAL_JUNCTION_MARGIN,
): number {
  return junctionX - margin;
}

/** Right edge of the on-wire ordinal (`textAnchor` end), flush left of the junction bar. */
export function cupPairOrdinalAnchorX(
  junctionX: number,
  margin = CUP_PAIR_ORDINAL_JUNCTION_MARGIN,
): number {
  return cupPairOrdinalLeftOfJunctionX(junctionX, margin);
}

/** Cup schematic wire label — short ordinal within the round (column shows the round). */
export function cupSchematicPairOrdinalShortLabel(pairKey: string): string {
  const trimmed = pairKey.trim();
  const match = trimmed.match(/(?:^|-)P(\d+)$/i);
  if (match) {
    return `P${match[1]}`;
  }
  return trimmed;
}

/** Keep in sync with `phase-schematic.css` pair-ordinal font sizes. */
export const CUP_PAIR_ORDINAL_FONT_SIZE_PX = {
  full: 10,
  crest: 10,
  compact: 9,
  compactTight: 8,
} as const;

export type CupPairOrdinalFontTier = keyof typeof CUP_PAIR_ORDINAL_FONT_SIZE_PX;

export const CUP_PAIR_ORDINAL_WIRE_CLEARANCE = 2;

/** Extra width factor so estimates stay above real tabular `Pn` rendering. */
const ORDINAL_WIDTH_SAFETY = 1.06;

function cupPairOrdinalWidthSafety(tier: CupPairOrdinalFontTier): number {
  return tier === 'compact' || tier === 'compactTight'
    ? 1
    : ORDINAL_WIDTH_SAFETY;
}

export function cupPairOrdinalHookTextMaxWidth(
  junctionX: number,
  wireStartX: number,
  margin = CUP_PAIR_ORDINAL_JUNCTION_MARGIN,
  wireClearance = CUP_PAIR_ORDINAL_WIRE_CLEARANCE,
): number {
  return cupPairOrdinalAnchorX(junctionX, margin) - wireStartX - wireClearance;
}

export function cupPairOrdinalFontTier(
  density: 'full' | 'crest' | 'compact',
  displayLabel: string,
  junctionX: number,
  wireStartX: number,
): Exclude<CupPairOrdinalFontTier, 'compactTight'> | 'compactTight' {
  if (density !== 'compact') {
    return density;
  }
  if (
    cupPairOrdinalFitsLeftOfJunction(
      junctionX,
      wireStartX,
      displayLabel,
      'compact',
    )
  ) {
    return 'compact';
  }
  return 'compactTight';
}

export function cupPairOrdinalFitsLeftOfJunction(
  junctionX: number,
  wireStartX: number,
  displayLabel: string,
  tier: CupPairOrdinalFontTier,
  margin = CUP_PAIR_ORDINAL_JUNCTION_MARGIN,
  wireClearance = CUP_PAIR_ORDINAL_WIRE_CLEARANCE,
): boolean {
  const maxWidth = cupPairOrdinalHookTextMaxWidth(
    junctionX,
    wireStartX,
    margin,
    wireClearance,
  );
  return cupPairOrdinalTextWidthPx(displayLabel, tier) <= maxWidth;
}

export function cupSlotLeftX(col: number, m: CupColumnMetrics): number {
  return col * (m.slotColW + m.colGap);
}

export function cupSlotRightX(col: number, m: CupColumnMetrics): number {
  return cupSlotLeftX(col, m) + m.slotColW;
}

/** Right end of the terminal junction wire (trophy lane) for the last bracket column. */
export function cupTerminalWireEndX(
  lastCol: number,
  m: CupColumnMetrics,
): number {
  return lastCol * (m.slotColW + m.colGap) + m.slotColW + m.colGap;
}

/** Pair ordinal centered in a gap, at least `minGap` px from each edge (text box, not center only). */
export function cupPairOrdinalLabelX(
  junctionX: number,
  towardX: number,
  minGap = 8,
  labelHalfWidth = 0,
): number {
  const low = Math.min(junctionX, towardX);
  const high = Math.max(junctionX, towardX);
  const clampedHigh = high - minGap - labelHalfWidth;
  const clampedLow = low + minGap + labelHalfWidth;
  if (clampedHigh < clampedLow) {
    return clampedHigh;
  }
  const center = (clampedLow + clampedHigh) / 2;
  return Math.min(Math.max(center, clampedLow), clampedHigh);
}

/** Per-character width at weight 500 tabular — derived from tier font size. */
export function cupPairOrdinalCharWidthPx(
  tier: CupPairOrdinalFontTier,
): number {
  const fontSize =
    tier === 'compactTight'
      ? CUP_PAIR_ORDINAL_FONT_SIZE_PX.compactTight
      : CUP_PAIR_ORDINAL_FONT_SIZE_PX[tier];
  const factor = tier === 'compact' || tier === 'compactTight' ? 0.42 : 0.56;
  return fontSize * factor * cupPairOrdinalWidthSafety(tier);
}

export function cupPairOrdinalTextWidthPx(
  displayLabel: string,
  tier: CupPairOrdinalFontTier,
): number {
  return displayLabel.length * cupPairOrdinalCharWidthPx(tier);
}

export function estimatePairOrdinalHalfWidth(
  displayLabel: string,
  tier: CupPairOrdinalFontTier,
): number {
  return cupPairOrdinalTextWidthPx(displayLabel, tier) / 2;
}

export function countHorizontalSegmentsToX(
  pathDs: readonly string[],
  x: number,
): number {
  let count = 0;
  for (const d of pathDs) {
    for (const seg of parseWirePath(d)) {
      if (seg.kind === 'H' && Math.abs(seg.x2 - x) < 0.001) {
        count += 1;
      }
    }
  }
  return count;
}

function findCupSlotColumnIndex(
  columns: (SchematicCase | null)[][],
  slotKey: string,
): { col: number; row: number } | null {
  for (let col = 0; col < columns.length; col += 1) {
    const colCases = columns[col] ?? [];
    for (let row = 0; row < colCases.length; row += 1) {
      if (colCases[row]?.formPosition.slotKey === slotKey) {
        return { col, row };
      }
    }
  }
  return null;
}

/** Incoming feed — left edge of the target slot (after scale; same coordinate space as slots). */
export function resolveFeedWireTargetAnchor(
  columns: (SchematicCase | null)[][],
  columnYs: number[][],
  slotKey: string,
  m: CupColumnMetrics,
  thirdPlaceLayout?: CupThirdPlaceLayout | null,
): { x: number; y: number } | null {
  const fromThird = thirdPlaceLayout
    ? resolveThirdPlaceSlotCenter(thirdPlaceLayout, slotKey, m)
    : null;
  if (fromThird) {
    return { x: thirdPlaceLayout!.left, y: fromThird.y };
  }
  const hit = findCupSlotColumnIndex(columns, slotKey);
  if (!hit) {
    return null;
  }
  const y = columnYs[hit.col]?.[hit.row];
  if (y == null) {
    return null;
  }
  return { x: cupSlotLeftX(hit.col, m), y };
}

/** Outgoing feed — right edge of the source confrontation column. */
export function resolveFeedWireSourceAnchor(
  connections: SchematicConnection[],
  columns: (SchematicCase | null)[][],
  columnYs: number[][],
  sourcePairKey: string,
  m: CupColumnMetrics,
): { x: number; y: number } | null {
  const conn = connections.find((c) => c.pairKey === sourcePairKey);
  if (!conn) {
    return null;
  }
  const colIndex = columns.findIndex((colCases) =>
    colCases.some(
      (c) =>
        c?.formPosition.slotKey === conn.slotAKey ||
        c?.formPosition.slotKey === conn.slotBKey,
    ),
  );
  if (colIndex < 0) {
    return null;
  }
  const colCases = columns[colIndex] ?? [];
  const ys = columnYs[colIndex] ?? [];
  const indexA = colCases.findIndex(
    (c) => c?.formPosition.slotKey === conn.slotAKey,
  );
  const indexB = colCases.findIndex(
    (c) => c?.formPosition.slotKey === conn.slotBKey,
  );
  const yA = ys[indexA];
  const yB = ys[indexB];
  if (yA == null || yB == null) {
    return null;
  }
  return { x: cupSlotRightX(colIndex, m), y: (yA + yB) / 2 };
}

export function isPointInsideSlotColumn(
  x: number,
  col: number,
  m: CupColumnMetrics,
): boolean {
  const left = cupSlotLeftX(col, m);
  const right = cupSlotRightX(col, m);
  return x > left && x < right;
}

/** Junction for column `col` toward the next bracket column (non-trophy). */
export function cupJunctionX(
  col: number,
  m: CupColumnMetrics,
  lastCol: number,
): number {
  return cupPairJunctionX(col, lastCol, m, false);
}

/**
 * Junction (on the pair vertical) → target left.
 * The source column pair connector already draws slot-right → junction; feeds must not repeat it.
 */
export function buildOrthoFeedWirePath(
  source: { x: number; y: number },
  target: { x: number; y: number },
  junctionX: number,
): string {
  const targetX = Math.max(junctionX, target.x - CUP_SLOT_WIRE_INSET);
  return `M ${junctionX} ${source.y} V ${target.y} H ${targetX}`;
}

export function resolveFeedWireSourceColumn(
  connections: readonly SchematicConnection[],
  columns: (SchematicCase | null)[][],
  sourcePairKey: string,
): number | null {
  const conn = connections.find((c) => c.pairKey === sourcePairKey);
  if (!conn) {
    return null;
  }
  const colIndex = columns.findIndex((colCases) =>
    colCases.some(
      (c) =>
        c?.formPosition.slotKey === conn.slotAKey ||
        c?.formPosition.slotKey === conn.slotBKey,
    ),
  );
  return colIndex >= 0 ? colIndex : null;
}

export type WireSegment =
  | { kind: 'H'; y: number; x1: number; x2: number }
  | { kind: 'V'; x: number; y1: number; y2: number }
  | { kind: 'M'; x: number; y: number };

/** Parses simple M / H / V paths emitted by the cup schematic (no cubics). */
export function pathHasHorizontalToX(d: string, x: number): boolean {
  return parseWirePath(d).some(
    (seg) => seg.kind === 'H' && Math.abs(seg.x2 - x) < 0.001,
  );
}

export function lastHorizontalWireSegment(
  d: string,
): Extract<WireSegment, { kind: 'H' }> | null {
  let last: Extract<WireSegment, { kind: 'H' }> | null = null;
  for (const seg of parseWirePath(d)) {
    if (seg.kind === 'H') {
      last = seg;
    }
  }
  return last;
}

export function parseWirePath(d: string): WireSegment[] {
  const tokens = d.trim().split(/[\s,]+/);
  const segments: WireSegment[] = [];
  let i = 0;
  let x = 0;
  let y = 0;
  while (i < tokens.length) {
    const cmd = tokens[i]!;
    if (cmd === 'M') {
      x = Number(tokens[i + 1]);
      y = Number(tokens[i + 2]);
      segments.push({ kind: 'M', x, y });
      i += 3;
    } else if (cmd === 'H') {
      const x2 = Number(tokens[i + 1]);
      segments.push({ kind: 'H', y, x1: x, x2 });
      x = x2;
      i += 2;
    } else if (cmd === 'V') {
      const y2 = Number(tokens[i + 1]);
      segments.push({ kind: 'V', x, y1: y, y2 });
      y = y2;
      i += 2;
    } else if (cmd === 'C') {
      break;
    } else {
      i += 1;
    }
  }
  return segments;
}

/** Horizontal segment extends left of the junction bar while reaching the target side. */
export function hasHorizontalLeftOfJunction(
  d: string,
  junctionX: number,
): boolean {
  for (const seg of parseWirePath(d)) {
    if (seg.kind !== 'H') {
      continue;
    }
    const xMin = Math.min(seg.x1, seg.x2);
    const xMax = Math.max(seg.x1, seg.x2);
    if (xMin < junctionX - 0.001 && xMax > junctionX + 0.001) {
      return true;
    }
  }
  return false;
}

/** Horizontal run strictly inside a slot column (between left and right edges). */
export function hasHorizontalInsideSlotColumn(
  d: string,
  col: number,
  m: CupColumnMetrics,
): boolean {
  const left = cupSlotLeftX(col, m);
  const right = cupSlotRightX(col, m);
  for (const seg of parseWirePath(d)) {
    if (seg.kind !== 'H') {
      continue;
    }
    const xMin = Math.min(seg.x1, seg.x2);
    const xMax = Math.max(seg.x1, seg.x2);
    if (xMin >= left - 0.001 && xMax <= right + 0.001 && xMax - xMin > 1) {
      return true;
    }
  }
  return false;
}
