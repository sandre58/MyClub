import type { QueryClient, QueryKey } from '@tanstack/react-query';
import { ApiError } from '../../api';
import { queryKeys } from '../../queryKeys';

/**
 * Identifiers of the match that just changed.
 * Every match command (score, status, sheet, recorded events) uses this shape.
 */
export type MatchMutationTarget = {
  matchId: string;
  stageId: string;
  competitionId: string;
};

const INVALIDATE_OPTIONS = {
  refetchType: 'active' as const,
};

/**
 * Reads that display facts derived from a match.
 * One list so a command cannot refresh the fiche and leave lists,
 * standings, or overviews fresh for the global staleTime.
 */
export function matchMutationQueryKeys(
  target: MatchMutationTarget,
): QueryKey[] {
  const { matchId, stageId, competitionId } = target;
  return [
    queryKeys.matches.detail(matchId),
    queryKeys.matches.byStage(stageId),
    queryKeys.competitions.matchHub(competitionId),
    queryKeys.competitions.structure(competitionId),
    // Every stage read: the played one and the ones it may feed.
    ['stages'],
    queryKeys.competitions.overview(competitionId),
    queryKeys.competitions.consultation(competitionId),
    queryKeys.competitions.attention(competitionId),
  ];
}

export async function invalidateAfterMatchMutation(
  queryClient: QueryClient,
  target: MatchMutationTarget,
): Promise<void> {
  // No schematic is on screen here: dropping them makes the next visit read fresh.
  queryClient.removeQueries({
    queryKey: queryKeys.stages.schematics,
    type: 'inactive',
  });
  await Promise.all(
    matchMutationQueryKeys(target).map((queryKey) =>
      queryClient.invalidateQueries({
        queryKey,
        ...INVALIDATE_OPTIONS,
      }),
    ),
  );
}

/**
 * A result can change what sibling legs and fed matches display. Their ids are
 * unknown here, so their cached reads are dropped and read fresh on next visit.
 */
export function forgetOtherMatchReads(queryClient: QueryClient): void {
  queryClient.removeQueries({ queryKey: ['matches'], type: 'inactive' });
}

/** The write was refused because the match is no longer as the screen shows it. */
export function isMatchConflict(error: unknown): boolean {
  return error instanceof ApiError && error.status === 409;
}

/** The correction was refused because the result on screen is out of date. */
export function isMatchResultChanged(error: unknown): boolean {
  return (
    error instanceof ApiError && error.code === 'Application.MatchResultChanged'
  );
}

/** The goal was refused because the match holds one the screen did not show. */
export function isRecordedGoalsChanged(error: unknown): boolean {
  return (
    error instanceof ApiError &&
    error.code === 'Application.RecordedGoalsChanged'
  );
}

/** The write was refused because the score on screen is out of date. */
export function isRunningScoreChanged(error: unknown): boolean {
  return (
    error instanceof ApiError &&
    error.code === 'Application.RunningScoreChanged'
  );
}
