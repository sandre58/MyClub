import type { SchematicCase } from '../../../types';
import type { CupColumnMetrics } from './cupSchematicColumnGeometry';

export function isThirdPlaceSchematicCase(c: SchematicCase): boolean {
  const key = c.formPosition.slotKey ?? '';
  if (key.startsWith('PF-')) {
    return true;
  }
  const roundName = c.formPosition.roundName ?? '';
  return roundName === 'Petite finale' || roundName === 'Third-place match';
}

export function peelThirdPlaceColumn(columns: SchematicCase[][]): {
  columns: SchematicCase[][];
  thirdPlaceCases: SchematicCase[] | null;
} {
  const pfIndex = columns.findIndex((col) =>
    col.some((c) => isThirdPlaceSchematicCase(c)),
  );
  if (pfIndex < 0) {
    return { columns, thirdPlaceCases: null };
  }
  const thirdPlaceCases = (columns[pfIndex] ?? []).filter(
    (c): c is SchematicCase => c != null,
  );
  const next = columns.filter((_, i) => i !== pfIndex);
  return { columns: next, thirdPlaceCases };
}

export type CupThirdPlaceLayout = {
  left: number;
  width: number;
  blockTop: number;
  blockHeight: number;
  cases: SchematicCase[];
  ys: number[];
};

export function measureThirdPlaceBlockHeight(m: CupColumnMetrics): number {
  return m.slotH * 2 + m.pairGap + m.groupGap;
}

export function buildThirdPlaceLayout(
  cases: SchematicCase[],
  finalColIndex: number,
  mainBracketHeight: number,
  m: CupColumnMetrics,
): CupThirdPlaceLayout {
  const left = finalColIndex * (m.slotColW + m.colGap);
  const blockTop = mainBracketHeight + m.groupGap;
  const blockHeight = m.slotH * 2 + m.pairGap;
  const ys = [
    blockTop + m.slotH / 2,
    blockTop + m.slotH + m.pairGap + m.slotH / 2,
  ];
  return {
    left,
    width: m.slotColW,
    blockTop,
    blockHeight,
    cases,
    ys,
  };
}

export function resolveThirdPlaceSlotCenter(
  layout: CupThirdPlaceLayout,
  slotKey: string,
  m: CupColumnMetrics,
): { x: number; y: number } | null {
  const index = layout.cases.findIndex(
    (c) => c.formPosition.slotKey === slotKey,
  );
  if (index < 0) {
    return null;
  }
  const y = layout.ys[index];
  if (y == null) {
    return null;
  }
  return { x: layout.left + m.slotColW / 2, y };
}
