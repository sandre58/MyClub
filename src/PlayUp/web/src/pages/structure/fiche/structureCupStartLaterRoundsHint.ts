// -----------------------------------------------------------------------
// Non-blocking Start warning for shaped cups (decision 2, 2026-12-01).
// Uses hub match-production gauge when Ready; planned form capacity in Draft.
// -----------------------------------------------------------------------

import {
  THIRD_PLACE_ROUND_NUMBER,
  cupRoundPreviewChain,
} from '../schematic/cupTreeShapeHelpers';
import type {
  StructureCupShapeDto,
  StructureCupTreeRoundReadDto,
  StructureStageHubSummary,
} from '../../../types';

const MATCH_PRODUCTION_COMPLETE = 'Complete';

function legsForCupTreeRound(
  cupTreeRounds: readonly StructureCupTreeRoundReadDto[],
  cupTreeRoundNumber: number,
  fallbackLegs: number,
): number {
  const row = cupTreeRounds.find(
    (round) => round.cupTreeRoundNumber === cupTreeRoundNumber,
  );
  const legs = row?.tieFormat.numberOfLegs;
  return legs != null && legs > 0 ? legs : fallbackLegs;
}

/** Planned match slots for the full cup form (mirrors shaped-cup Prévus capacity). */
export function resolveShapedCupPlannedMatchSlots(
  cupShape: StructureCupShapeDto,
  cupTreeRounds: readonly StructureCupTreeRoundReadDto[] | null | undefined,
  defaultLegs = 1,
): number {
  const rounds = cupTreeRounds ?? [];
  const preview = cupRoundPreviewChain(
    cupShape.firstRoundConfrontations,
    cupShape.roundCount,
  );
  let total = 0;
  for (let index = 0; index < preview.length; index += 1) {
    const legs = legsForCupTreeRound(rounds, index + 1, defaultLegs);
    total += preview[index]! * legs;
  }
  if (cupShape.thirdPlace) {
    total += legsForCupTreeRound(rounds, THIRD_PLACE_ROUND_NUMBER, defaultLegs);
  }
  return total;
}

function shapedFormHasLaterRoundsOrThirdPlace(
  shape: StructureCupShapeDto,
): boolean {
  return shape.roundCount >= 2 || shape.thirdPlace;
}

function cupFormMatchProductionIncomplete(
  stage: StructureStageHubSummary,
): boolean {
  const presentation = stage.matchProductionPresentation;
  if (
    presentation?.productionVisible &&
    presentation.showPrimaryGauge !== false
  ) {
    const gauge = presentation.primaryGauge;
    return (
      gauge.capacity > 0 &&
      (gauge.current < gauge.capacity ||
        gauge.messageCode !== MATCH_PRODUCTION_COMPLETE)
    );
  }

  const planned = resolveShapedCupPlannedMatchSlots(
    stage.cupShape!,
    stage.cupTreeRounds,
    stage.defaultTieFormat?.numberOfLegs ?? 1,
  );
  return planned > 0 && stage.matchCount < planned;
}

/**
 * Whether to show the non-blocking alert before Start when later competitive
 * rounds or third place still lack materialized matches.
 */
export function shouldShowCupStartLaterRoundsHint(
  stage: StructureStageHubSummary | null | undefined,
): boolean {
  const shape = stage?.cupShape;
  if (!shape) {
    return false;
  }
  if (stage.status !== 'Ready' && stage.status !== 'Draft') {
    return false;
  }
  if (!shapedFormHasLaterRoundsOrThirdPlace(shape)) {
    return false;
  }
  return cupFormMatchProductionIncomplete(stage);
}
