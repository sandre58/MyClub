import type { StructureStageHubSummary, StructureView } from '../../../types';
import { projectPresentedStageIssueCodes } from '../../../model/structure/issues/structureDiagnosticPresentation';

/**
 * Test-only Host shape for fixtures. Production SPA reads `presentedIssueCodes`
 * and does not apply this rule.
 * Mirrors BuildReadiness: Groups + draw engaged + null pots emits MissingPotRules
 * on blocker details, which CollectPresentedIssueCodes folds into the codes.
 */
function fixtureHostEmitsMissingPotRules(
  stage: StructureStageHubSummary,
): boolean {
  return (
    stage.formatKind === 'Groups' &&
    stage.hasDrawRules &&
    stage.numberOfPots == null
  );
}

/**
 * Test-only: build explicit `presentedIssueCodes` for fixtures (Host graph slice, plus
 * MissingPotRules when Host readiness would emit it).
 * Do not use in production code.
 */
export function fixturePresentedIssueCodesFromStructure(
  _data: StructureView,
  stage: StructureStageHubSummary,
): string[] {
  if (stage.status === 'Completed') {
    return [];
  }
  const projected = projectPresentedStageIssueCodes(
    stage.structureIssues ?? [],
    stage,
  );
  if (
    fixtureHostEmitsMissingPotRules(stage) &&
    !projected.includes('MissingPotRules')
  ) {
    projected.push('MissingPotRules');
  }
  return projected;
}

/** Merge fixture stage with Host-shaped `presentedIssueCodes` when omitted. */
export function withFixturePresentedIssueCodes(
  data: StructureView,
  stage: StructureStageHubSummary,
): StructureStageHubSummary {
  if (stage.presentedIssueCodes != null) {
    return stage;
  }
  return {
    ...stage,
    presentedIssueCodes: fixturePresentedIssueCodesFromStructure(data, stage),
  };
}
