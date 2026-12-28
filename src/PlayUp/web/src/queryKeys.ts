/**
 * TanStack Query keys — single source for reads and invalidations.
 * Keep arrays stable; do not invent parallel string shapes.
 * Invalidating one read must not restart a sibling: two keys invalidated together
 * may not be prefixes of one another. `stages.detail` is the exception; it covers
 * the previews of that stage.
 */
export const queryKeys = {
  competitions: {
    all: ['competitions'] as const,
    /** Every read of one competition. */
    scope: (competitionId: string) => ['competitions', competitionId] as const,
    detail: (competitionId: string) =>
      ['competitions', competitionId, 'detail'] as const,
    overview: (competitionId: string) =>
      ['competitions', competitionId, 'overview'] as const,
    structure: (competitionId: string) =>
      ['competitions', competitionId, 'structure'] as const,
    attention: (competitionId: string) =>
      ['competitions', competitionId, 'attention'] as const,
    consultation: (competitionId: string) =>
      ['competitions', competitionId, 'consultation'] as const,
    matchHub: (competitionId: string) =>
      ['competitions', competitionId, 'matches-hub'] as const,
  },
  stages: {
    detail: (stageId: string) => ['stages', stageId] as const,
    schematics: ['schematics'] as const,
    schematic: (stageId: string) => ['schematics', stageId] as const,
    definitiveReleasePreview: (sourceId: string, destinationId: string) =>
      [
        'stages',
        sourceId,
        'definitive-release-preview',
        destinationId,
      ] as const,
    definitiveDeletedReleasePreview: (destinationId: string) =>
      ['stages', destinationId, 'definitive-deleted-release-preview'] as const,
    swissNextRoundPreview: (stageId: string) =>
      ['stages', stageId, 'swiss-next-round-preview'] as const,
  },
  matches: {
    detail: (matchId: string) => ['matches', matchId] as const,
    byStage: (stageId: string) => ['matches', 'by-stage', stageId] as const,
  },
} as const;
