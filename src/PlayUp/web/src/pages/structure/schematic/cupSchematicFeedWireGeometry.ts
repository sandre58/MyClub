import type { SchematicCase, SchematicConnection } from '../../../types';
import type { CupColumnMetrics } from './cupSchematicColumnGeometry';
import {
  type CupThirdPlaceLayout,
  resolveThirdPlaceSlotCenter,
} from './cupSchematicThirdPlace';

export function cupSlotLeftX(col: number, m: CupColumnMetrics): number {
  return col * (m.slotColW + m.colGap);
}

export function cupSlotRightX(col: number, m: CupColumnMetrics): number {
  return cupSlotLeftX(col, m) + m.slotColW;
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
