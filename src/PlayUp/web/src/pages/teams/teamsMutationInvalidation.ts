import type { QueryClient } from '@tanstack/react-query';
import { queryKeys } from '../../queryKeys';

export async function invalidateAfterTeamsMutation(
  queryClient: QueryClient,
  competitionId: string,
) {
  await Promise.all(
    [
      queryKeys.competitions.scope(competitionId),
      ['stages'],
      queryKeys.stages.schematics,
      ['matches'],
    ].map((queryKey) => queryClient.invalidateQueries({ queryKey })),
  );
}
