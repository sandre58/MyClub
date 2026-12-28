import type { SchematicCase } from '../../../types';
import {
  buildCupColumnYsForColumns,
  type CupColumnMetrics,
} from './cupSchematicColumnGeometry';
import { measureCupSchematicLayoutWidth } from './cupSchematicLayoutWidth';
import { measureThirdPlaceBlockHeight } from './cupSchematicThirdPlace';

export type SchematicCupDensity = 'full' | 'crest' | 'compact';

export type CupLayoutMetrics = CupColumnMetrics & {
  roundHeaderH: number;
};

export function cupMetrics(density: SchematicCupDensity): CupLayoutMetrics {
  if (density === 'compact') {
    return {
      slotH: 28,
      pairGap: 4,
      groupGap: 10,
      colGap: 52,
      slotColW: 88,
      roundHeaderH: 32,
    };
  }
  if (density === 'crest') {
    return {
      slotH: 34,
      pairGap: 5,
      groupGap: 12,
      colGap: 64,
      slotColW: 112,
      roundHeaderH: 28,
    };
  }
  return {
    slotH: 48,
    pairGap: 6,
    groupGap: 16,
    colGap: 88,
    slotColW: 148,
    roundHeaderH: 28,
  };
}

export function cupColumnYsWithHeaderOffset(
  columns: (SchematicCase | null)[][],
  m: CupLayoutMetrics,
  includeRoundHeaders: boolean,
): number[][] {
  const base = buildCupColumnYsForColumns(columns, m);
  if (!includeRoundHeaders) {
    return base;
  }
  return base.map((ys) => ys.map((y) => y + m.roundHeaderH));
}

export function measureCupMultiSize(
  roundCount: number,
  leafCount: number,
  m: CupLayoutMetrics,
  championPairTerminal: boolean,
  withThirdPlaceBlock = false,
  includeRoundHeaders = true,
): { width: number; height: number } {
  const pairCount = Math.max(leafCount / 2, 1);
  const pairSpan = 2 * m.slotH + m.pairGap;
  const height =
    (includeRoundHeaders ? m.roundHeaderH : 0) +
    pairCount * pairSpan +
    (pairCount - 1) * m.groupGap +
    (withThirdPlaceBlock ? measureThirdPlaceBlockHeight(m) : 0);
  const width = measureCupSchematicLayoutWidth(
    roundCount,
    championPairTerminal,
    m,
  );
  return { width, height };
}
