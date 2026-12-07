import type { TFunction } from 'i18next';

import type { DynamicTranslate } from '../../../i18n/dynamicTranslate';
import type {
  StructureCupTreeRoundReadDto,
  StructureMaterialize,
  StructureStageHubSummary,
} from '../../../types';
import { THIRD_PLACE_ROUND_NUMBER } from '../schematic/cupTreeShapeHelpers';

export function cupMatchProductionShowsPerRoundBreakdown(
  stage: StructureStageHubSummary,
): boolean {
  const rounds = stage.cupTreeRounds;
  return (rounds?.length ?? 0) > 1;
}

export function cupMatchProductionRoundRows(
  stage: StructureStageHubSummary,
): StructureCupTreeRoundReadDto[] {
  const rounds = stage.cupTreeRounds;
  if (!rounds?.length) {
    return [];
  }
  return [...rounds].sort(compareCupTreeRoundRows);
}

function compareCupTreeRoundRows(
  a: StructureCupTreeRoundReadDto,
  b: StructureCupTreeRoundReadDto,
): number {
  const aThird = a.cupTreeRoundNumber === THIRD_PLACE_ROUND_NUMBER;
  const bThird = b.cupTreeRoundNumber === THIRD_PLACE_ROUND_NUMBER;
  if (aThird !== bThird) {
    return aThird ? 1 : -1;
  }
  return a.cupTreeRoundNumber - b.cupTreeRoundNumber;
}

function resolveMonoRoundCupLabel(stage: StructureStageHubSummary): string {
  const segmentRound =
    stage.confrontationSegments?.[0]?.rounds?.[0]?.name?.trim();
  if (segmentRound) {
    return segmentRound;
  }
  return 'Tour principal';
}

function roundDisplayName(round: StructureCupTreeRoundReadDto): string {
  return round.name?.trim() || `Tour ${round.cupTreeRoundNumber}`;
}

function thirdPlaceRoundEligibleForParallelMaterialize(
  stage: StructureStageHubSummary,
  materialize: StructureMaterialize,
): StructureCupTreeRoundReadDto | null {
  const shape = stage.cupShape;
  const creatableNumber = materialize.creatableRoundCupTreeRoundNumber;
  if (
    shape?.thirdPlace !== true ||
    creatableNumber == null ||
    creatableNumber !== shape.roundCount
  ) {
    return null;
  }
  const thirdPlace = stage.cupTreeRounds?.find(
    (row) => row.cupTreeRoundNumber === THIRD_PLACE_ROUND_NUMBER,
  );
  if (!thirdPlace || thirdPlace.materializeEligibleCount <= 0) {
    return null;
  }
  return thirdPlace;
}

/** Round names for the creatable materialize scope (finale + petite finale when both are eligible). */
function joinRoundNames(names: string[], t: DynamicTranslate): string {
  if (names.length <= 1) {
    return names[0] ?? '';
  }
  if (names.length === 2) {
    return t('fiche.materialize.creatableRoundNamesPair', {
      first: names[0],
      second: names[1],
    });
  }
  return names.join(', ');
}

export function resolveCupMaterializeCreatableRoundNames(
  stage: StructureStageHubSummary,
  materialize: StructureMaterialize,
  t: DynamicTranslate,
): string {
  const rounds = stage.cupTreeRounds;
  if (!rounds?.length) {
    return resolveMonoRoundCupLabel(stage);
  }

  const creatableNumber = materialize.creatableRoundCupTreeRoundNumber;
  const primary =
    creatableNumber == null
      ? null
      : rounds.find((row) => row.cupTreeRoundNumber === creatableNumber);

  const names: string[] = [];
  if (primary) {
    names.push(roundDisplayName(primary));
  } else if (rounds.length === 1) {
    names.push(roundDisplayName(rounds[0]!));
  }

  const thirdPlace = thirdPlaceRoundEligibleForParallelMaterialize(
    stage,
    materialize,
  );
  if (
    thirdPlace &&
    !names.some((name) => name === roundDisplayName(thirdPlace))
  ) {
    names.push(roundDisplayName(thirdPlace));
  }

  if (names.length === 0) {
    return resolveMonoRoundCupLabel(stage);
  }
  return joinRoundNames(names, t);
}

export function formatCupMaterializeActionLabel(
  tActions: TFunction<'actions'>,
  materialize: StructureMaterialize,
  roundNames: string,
): string {
  const complete = materialize.labelVariant === 'complete';
  const commandCode = materialize.commandCode;
  const fromSlots = commandCode === 'MaterializeFromOccupiedSlots';
  const key = complete
    ? fromSlots
      ? 'MaterializeFromOccupiedSlotsCompleteWithRound'
      : 'MaterializeMatchesCompleteWithRound'
    : fromSlots
      ? 'MaterializeFromOccupiedSlotsWithRound'
      : 'MaterializeMatchesWithRound';
  return tActions(key, { roundNames });
}

export function shouldShowCupEntryMaterializedMatchesStartAlert(
  stage: StructureStageHubSummary,
): boolean {
  if (stage.status !== 'Ready' || stage.formatKind !== 'Cup') {
    return false;
  }
  const transition = stage.lifecycle?.transition;
  if (transition?.code !== 'StartStage' || transition.enabled) {
    return false;
  }
  if (transition.disabledReasonCode !== 'IncompleteEntryRound') {
    return false;
  }
  const materialize = stage.materialize;
  if (!materialize || materialize.materializedCount <= 0) {
    return false;
  }
  const canonical = materialize.canonicalEntryPairCount ?? 0;
  const undetermined = materialize.undeterminedCanonicalEntryPairCount ?? 0;
  return canonical > 0 && undetermined <= 0;
}
