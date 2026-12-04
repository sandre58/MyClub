import type { SchematicCase } from '../../../types';

export type CupColumnMetrics = {
  slotH: number;
  pairGap: number;
  groupGap: number;
  colGap: number;
  slotColW: number;
};

function buildCupColumnYs(leafCount: number, m: CupColumnMetrics): number[][] {
  const pairCount = leafCount / 2;
  const pairSpan = 2 * m.slotH + m.pairGap;
  const leafYs: number[] = [];
  for (let p = 0; p < pairCount; p += 1) {
    const top = p * (pairSpan + m.groupGap);
    leafYs.push(top + m.slotH / 2);
    leafYs.push(top + m.slotH + m.pairGap + m.slotH / 2);
  }

  const columns: number[][] = [leafYs];
  let prev = leafYs;
  while (prev.length > 1) {
    const next: number[] = [];
    for (let i = 0; i < prev.length / 2; i += 1) {
      next.push((prev[i * 2]! + prev[i * 2 + 1]!) / 2);
    }
    columns.push(next);
    prev = next;
  }
  return columns;
}

/** Y centers per column — matches each column's real slot count (shaped cups, third place). */
export function buildCupColumnYsForColumns(
  columns: readonly (readonly (SchematicCase | null)[])[],
  m: CupColumnMetrics,
): number[][] {
  const leafCount = columns[0]?.length ?? 0;
  if (leafCount < 1 || (leafCount > 1 && leafCount % 2 !== 0)) {
    return columns.map(() => []);
  }
  if (leafCount === 1) {
    return columns.map((colCases) =>
      colCases.length >= 1 ? [m.slotH / 2] : [],
    );
  }

  const halving = buildCupColumnYs(leafCount, m);
  const pairCount = leafCount / 2;
  const pairSpan = 2 * m.slotH + m.pairGap;
  const totalHeight = pairCount * pairSpan + (pairCount - 1) * m.groupGap;

  return columns.map((colCases, colIndex) => {
    const slotCount = colCases.length;
    if (slotCount === 0) {
      return [];
    }
    const halvingCol = halving[colIndex];
    if (halvingCol && halvingCol.length === slotCount) {
      return halvingCol;
    }
    if (slotCount === 1) {
      return [totalHeight / 2];
    }
    const margin = m.slotH / 2;
    const inner = totalHeight - margin * 2;
    const step = inner / (slotCount - 1);
    return Array.from({ length: slotCount }, (_, i) => margin + i * step);
  });
}
