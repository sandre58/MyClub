import type { QueryClient } from '@tanstack/react-query';

import { queryKeys } from '../../../queryKeys';
import {
  invalidateStructureQueries,
  scheduleQueryRefresh,
} from '../shared/structureInvalidation';

/** After a Swiss round is created — Structure, Overview, matches, consultation. */
export async function refreshAfterSwissNextRoundCreated(
  queryClient: QueryClient,
  competitionId: string,
  stageId: string,
): Promise<void> {
  await invalidateStructureQueries(
    queryClient,
    competitionId,
    ['competitionReads', 'hubStageShell'],
    { stageId },
  );
  scheduleQueryRefresh(queryClient, queryKeys.matches.byStage(stageId));
  scheduleQueryRefresh(
    queryClient,
    queryKeys.competitions.matchHub(competitionId),
  );
}
