import type { StructureStageHubSummary } from '../../../types';

export function swissGenerateDisplayedBlockers(
  stage: StructureStageHubSummary,
  omitBlockerCodes: readonly string[] = [],
): string[] {
  const readiness = stage.swissGenerateNextRound;
  if (readiness == null) {
    return [];
  }
  return readiness.blockerCodes
    .filter((code) => code.trim().length > 0)
    .filter((code) => !omitBlockerCodes.includes(code));
}

export function swissGenerateNextRoundClusterVisible(
  stage: StructureStageHubSummary,
): boolean {
  const readiness = stage.swissGenerateNextRound;
  if (readiness == null) {
    return false;
  }
  // Round 1 is created from entry cases (materialize), not GenerateNextRound.
  if ((readiness.generatedRoundCount ?? 0) < 1) {
    return false;
  }
  return (
    stage.formatKind === 'Swiss' &&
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

/** Running Swiss tile: generate cluster still shows the tour button (not rounds complete). */
export function swissShowsGenerateButtonInCluster(
  stage: StructureStageHubSummary,
): boolean {
  const readiness = stage.swissGenerateNextRound;
  if (!swissGenerateNextRoundClusterVisible(stage) || readiness == null) {
    return false;
  }
  return !readiness.blockerCodes.includes('SwissRoundsComplete');
}

/** Sole blocker SwissAwaitingRoundResults — legend moves to the Terminés gauge. */
export function isSwissAwaitingRoundResultsOnlyBlocker(
  stage: StructureStageHubSummary,
): boolean {
  if (stage.formatKind !== 'Swiss' || stage.status !== 'Running') {
    return false;
  }
  const readiness = stage.swissGenerateNextRound;
  if (readiness == null || readiness.ready) {
    return false;
  }
  const blockers = readiness.blockerCodes.filter(
    (code) => code.trim().length > 0,
  );
  return blockers.length === 1 && blockers[0] === 'SwissAwaitingRoundResults';
}
