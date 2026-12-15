import type {
  StructureStageHubSummary,
  StructureStageLifecycleMatchProgress,
} from '../../../types';
import type { MaterializePresentation } from '../fiche/structureMaterializeCopy';
import { showViewMaterializedMatchesLink } from '../fiche/structureMaterializeCopy';
import {
  matchProductionDematerializeVisible,
  matchProductionMaterializeVisible,
  resolveMatchProductionGaugeView,
} from './structureMatchProductionPresentation';
import { shouldShowMatchsLifecycle } from '../fiche/structurePhaseStatusBandModel';
import { resolveSwissMatchsGuidance } from './swissMatchsGuidance';
import {
  swissGenerateNextRoundClusterVisible,
  swissServerBlockersDisplayedInMatchs,
} from './swissGenerateNextRoundStructure';

/** Mirrors `MatchesColumn` body/toolbar signals when `omitLifecycle` (aside-matchs). */
export type AsideMatchsStripContent = {
  showProductionBody: boolean;
  showProductionLeadingActions: boolean;
  showExploitationProgress: boolean;
  /** Swiss sport guidance without classic match production projection. */
  showSwissGuidanceOnly: boolean;
  /** Swiss next-round readiness + generate CTA (server SoT). */
  showSwissNextRoundCluster: boolean;
  /** Toolbar link when the hub exposes attached matches (any non-Draft status). */
  showViewMatchesLink: boolean;
};

/**
 * Pure contract for what the aside Matchs strip can present (O-MAT-VIS-1).
 * Shared with fiche tile visibility — not used for composition layout.
 */
export function resolveAsideMatchsStripContent(
  stage: StructureStageHubSummary,
  _presentation: MaterializePresentation | null,
): AsideMatchsStripContent {
  const none: AsideMatchsStripContent = {
    showProductionBody: false,
    showProductionLeadingActions: false,
    showExploitationProgress: false,
    showSwissGuidanceOnly: false,
    showSwissNextRoundCluster: false,
    showViewMatchesLink: false,
  };

  if (stage.status === 'Draft') {
    return none;
  }

  const materialize = stage.materialize;
  const dematerialize = stage.dematerialize;
  const progress = resolveMatchExploitationProgress(stage);
  const showExploitationProgress =
    shouldShowMatchExploitationProgress(stage) && progress != null;

  const showViewMatchesLink = showViewMaterializedMatchesLink(
    stage,
    materialize ?? undefined,
  );

  if (stage.status === 'Completed') {
    return {
      ...none,
      showExploitationProgress,
      showViewMatchesLink,
    };
  }

  const hubProduction = stage.matchProductionPresentation;
  const showProduction = hubProduction?.productionVisible === true;
  const gaugeRatio = resolveMatchProductionGaugeView(stage)?.ratio ?? null;
  const swissGuidance =
    stage.formatKind === 'Swiss' && !swissServerBlockersDisplayedInMatchs(stage)
      ? resolveSwissMatchsGuidance(stage)
      : null;
  const swissNextRoundCluster = swissGenerateNextRoundClusterVisible(stage);
  const swissTourOneMaterializeLeading =
    stage.formatKind === 'Swiss' && matchProductionMaterializeVisible(stage);
  const showSwissGuidanceOnly =
    swissGuidance != null &&
    hubProduction?.productionVisible !== true &&
    !swissNextRoundCluster &&
    !swissTourOneMaterializeLeading;
  const hubExploitationOnly =
    hubProduction?.productionVisible === true &&
    hubProduction.showPrimaryGauge === false;
  const showProductionBody =
    gaugeRatio != null ||
    hubProduction?.frozenPartial != null ||
    hubProduction?.prerequisiteGauge != null ||
    showSwissGuidanceOnly ||
    swissNextRoundCluster ||
    swissTourOneMaterializeLeading ||
    (!hubExploitationOnly &&
      showProduction &&
      (materialize != null || dematerialize != null));
  const swissDematerializeLeading =
    stage.formatKind === 'Swiss' && stage.dematerialize?.enabled === true;
  const showProductionLeadingActions =
    swissDematerializeLeading ||
    swissTourOneMaterializeLeading ||
    (showProduction &&
      (matchProductionMaterializeVisible(stage) ||
        matchProductionDematerializeVisible(stage)));

  return {
    showProductionBody,
    showProductionLeadingActions,
    showExploitationProgress,
    showSwissGuidanceOnly,
    showSwissNextRoundCluster: swissNextRoundCluster,
    showViewMatchesLink,
  };
}

export function hasUsefulAsideMatchsContent(
  stage: StructureStageHubSummary,
  presentation: MaterializePresentation | null,
): boolean {
  if (stage.status === 'Draft') {
    return false;
  }
  const content = resolveAsideMatchsStripContent(stage, presentation);
  return (
    content.showProductionBody ||
    content.showProductionLeadingActions ||
    content.showExploitationProgress ||
    content.showSwissNextRoundCluster ||
    content.showViewMatchesLink
  );
}

/** Aside Matchs tile — hidden in Draft; visible only when aside strip has useful content. */
export function shouldShowAsideMatchsTile(
  stage: StructureStageHubSummary,
  presentation: MaterializePresentation | null,
): boolean {
  return hasUsefulAsideMatchsContent(stage, presentation);
}

/** When the operational strip should include the Matchs column. */
export function shouldShowMatchsSection(
  stage: StructureStageHubSummary,
): boolean {
  if (stage.status !== 'Completed') {
    return (
      shouldShowMatchsLifecycle(stage) ||
      stage.matchProductionPresentation?.productionVisible === true ||
      swissGenerateNextRoundClusterVisible(stage) ||
      Boolean(stage.materialize ?? stage.dematerialize)
    );
  }
  const progressTotal = stage.lifecycle?.matchProgress?.total ?? 0;
  return stage.matchCount > 0 || progressTotal > 0;
}

/**
 * Production gauge + materialize/dematerialize actions in Matchs.
 * Running/Suspended: only when the read model still exposes actionable production.
 */
export function shouldShowProductionInMatchsSection(
  stage: StructureStageHubSummary,
): boolean {
  return stage.matchProductionPresentation?.productionVisible === true;
}

/** Swiss Ready may omit lifecycle.matchProgress while matches exist (round 1 generated). */
export function resolveMatchExploitationProgress(
  stage: StructureStageHubSummary,
): StructureStageLifecycleMatchProgress | null {
  const progress = stage.lifecycle?.matchProgress;
  if (progress != null) {
    return progress;
  }
  if (
    stage.formatKind === 'Swiss' &&
    stage.status === 'Ready' &&
    (stage.matchCount ?? 0) > 0
  ) {
    const total = stage.matchCount ?? 0;
    return {
      total,
      finished: 0,
      open: total,
      cancelled: 0,
      canComplete: false,
    };
  }
  return null;
}

export function shouldShowMatchExploitationProgress(
  stage: StructureStageHubSummary,
): boolean {
  const progress = resolveMatchExploitationProgress(stage);
  if (stage.status === 'Running' || stage.status === 'Suspended') {
    return progress != null;
  }
  if (stage.status === 'Ready') {
    return (
      stage.formatKind === 'Swiss' &&
      progress != null &&
      ((progress.total ?? 0) > 0 || stage.matchCount > 0)
    );
  }
  if (stage.status === 'Completed') {
    return (progress?.total ?? 0) > 0 || stage.matchCount > 0;
  }
  return false;
}
