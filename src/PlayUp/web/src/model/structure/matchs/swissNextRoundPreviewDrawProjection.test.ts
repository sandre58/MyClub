import { describe, expect, it } from 'vitest';

import { swissPreviewPairsToDrawRows } from './swissNextRoundPreviewDrawProjection';

describe('swissPreviewPairsToDrawRows', () => {
  const pairs = [
    {
      homeEntryId: 'home-1',
      homeDisplayName: 'Alpha',
      awayEntryId: 'away-1',
      awayDisplayName: 'Beta',
    },
  ];

  it('attaches standings to the correct sides', () => {
    const rows = swissPreviewPairsToDrawRows(
      pairs,
      'Unknown',
      [
        { entryId: 'home-1', rank: 1, points: 6 },
        { entryId: 'away-1', rank: 3, points: 0 },
      ],
      (rank, points) => `#${rank} · ${points} pt`,
    );

    expect(rows[0]?.sideA.standing).toEqual({ rank: 1, points: 6 });
    expect(rows[0]?.sideB.standing).toEqual({ rank: 3, points: 0 });
    expect(rows[0]?.sideA.ariaLabel).toBe('Alpha, #1 · 6 pt');
    expect(rows[0]?.sideB.ariaLabel).toBe('Beta, #3 · 0 pt');
  });

  it('leaves sides unchanged when standings are absent', () => {
    const rows = swissPreviewPairsToDrawRows(pairs, 'Unknown');
    expect(rows[0]?.sideA.standing).toBeUndefined();
    expect(rows[0]?.sideB.ariaLabel).toBeUndefined();
  });
});
