import { confrontationsAtCompetitiveRound } from './cupTreeShapeHelpers';

export const CUP_MINI_SCHEMATIC_MAX_BRICKS = 4;

export function cupMiniSchematicBrickCount(confrontations: number): {
  visibleBricks: number;
  overflow: number;
} {
  const matches = Math.max(0, Math.floor(confrontations));
  const visibleBricks = Math.min(matches, CUP_MINI_SCHEMATIC_MAX_BRICKS);
  const overflow =
    matches > CUP_MINI_SCHEMATIC_MAX_BRICKS
      ? matches - CUP_MINI_SCHEMATIC_MAX_BRICKS
      : 0;
  return { visibleBricks, overflow };
}

export type CupMiniSchematicRoundColumn = {
  roundNumber: number;
  confrontations: number;
};

export function cupMiniSchematicRoundColumns(
  firstRoundConfrontations: number,
  roundCount: number,
): CupMiniSchematicRoundColumn[] {
  return Array.from({ length: roundCount }, (_, index) => {
    const roundNumber = index + 1;
    return {
      roundNumber,
      confrontations: confrontationsAtCompetitiveRound(
        firstRoundConfrontations,
        roundNumber,
      ),
    };
  });
}
