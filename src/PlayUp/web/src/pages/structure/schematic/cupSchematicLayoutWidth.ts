export type CupLayoutMetrics = {
  slotH: number;
  pairGap: number;
  groupGap: number;
  colGap: number;
  slotColW: number;
};

/** Layout width for density fit (real columns only — no phantom rounds). */
export function measureCupSchematicLayoutWidth(
  columnCount: number,
  championPairTerminal: boolean,
  m: CupLayoutMetrics,
): number {
  const junctionEnd =
    columnCount <= 0
      ? m.slotColW + m.colGap
      : (Math.max(columnCount, 1) - 1) * (m.slotColW + m.colGap) +
        m.slotColW +
        m.colGap;
  return junctionEnd + (championPairTerminal ? 32 : 0);
}
