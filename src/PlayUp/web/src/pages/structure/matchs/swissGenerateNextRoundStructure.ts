import type { StructureStageHubSummary } from '../../../types';

export function swissGenerateNextRoundClusterVisible(
  stage: StructureStageHubSummary,
): boolean {
  return (
    stage.formatKind === 'Swiss' &&
    stage.swissGenerateNextRound != null &&
    (stage.status === 'Ready' ||
      stage.status === 'Running' ||
      stage.status === 'Suspended')
  );
}

/** Server blockers shown in the Matchs cluster (Running/Suspended, not ready). */
export function swissServerBlockersDisplayedInMatchs(
  stage: StructureStageHubSummary,
): boolean {
  if (!swissGenerateNextRoundClusterVisible(stage)) {
    return false;
  }
  const readiness = stage.swissGenerateNextRound;
  if (readiness == null || readiness.ready) {
    return false;
  }
  return readiness.blockerCodes.some((code) => code.trim().length > 0);
}
