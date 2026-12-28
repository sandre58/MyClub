import { describe, expect, it } from 'vitest';
import {
  cupMiniSchematicBrickCount,
  cupMiniSchematicRoundColumns,
  CUP_MINI_SCHEMATIC_MAX_BRICKS,
} from './cupMiniSchematicDisplay';
import { cupMiniSchematicUsesNamedRoundLabels } from './cupTreeShapeHelpers';

describe('cupMiniSchematicBrickCount', () => {
  it('caps visible bricks at four with overflow', () => {
    expect(cupMiniSchematicBrickCount(3)).toEqual({
      visibleBricks: 3,
      overflow: 0,
    });
    expect(cupMiniSchematicBrickCount(6)).toEqual({
      visibleBricks: CUP_MINI_SCHEMATIC_MAX_BRICKS,
      overflow: 2,
    });
  });
});

describe('cupMiniSchematicRoundColumns', () => {
  it('lists confrontations per selected round', () => {
    expect(cupMiniSchematicRoundColumns(6, 2)).toEqual([
      { roundNumber: 1, confrontations: 6 },
      { roundNumber: 2, confrontations: 3 },
    ]);
    expect(cupMiniSchematicRoundColumns(8, 4)).toEqual([
      { roundNumber: 1, confrontations: 8 },
      { roundNumber: 2, confrontations: 4 },
      { roundNumber: 3, confrontations: 2 },
      { roundNumber: 4, confrontations: 1 },
    ]);
  });
});

describe('cupMiniSchematicUsesNamedRoundLabels', () => {
  it('uses numbered rounds unless the bracket ends with a one-match final', () => {
    expect(cupMiniSchematicUsesNamedRoundLabels(8, 1)).toBe(false);
    expect(cupMiniSchematicUsesNamedRoundLabels(8, 3)).toBe(false);
    expect(cupMiniSchematicUsesNamedRoundLabels(8, 4)).toBe(true);
    expect(cupMiniSchematicUsesNamedRoundLabels(6, 2)).toBe(false);
    expect(cupMiniSchematicUsesNamedRoundLabels(2, 2)).toBe(true);
  });
});
