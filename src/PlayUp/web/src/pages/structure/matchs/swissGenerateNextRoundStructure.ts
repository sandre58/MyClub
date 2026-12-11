import type { StructureStageHubSummary } from '../../../types';

export function swissGenerateNextRoundClusterVisible(
  stage: StructureStageHubSummary,
): boolean {
  return (
    stage.formatKind === 'Swiss' &&
    stage.swissGenerateNextRound != null &&
    (stage.status === 'Running' || stage.status === 'Suspended')
  );
}

export function swissServerBlockersTakePrecedence(
  stage: StructureStageHubSummary,
): boolean {
  const codes = stage.swissGenerateNextRound?.blockerCodes ?? [];
  return codes.some((code) => code.trim().length > 0);
}
