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

function resolveMonoRoundCupLabel(
  stage: StructureStageHubSummary,
  t: DynamicTranslate,
): string {
  const segmentRound =
    stage.confrontationSegments?.[0]?.rounds?.[0]?.name?.trim();
  if (segmentRound) {
    return segmentRound;
  }
  return t('fiche.materialize.defaultCreatableCupRound');
}

function roundDisplayName(
  round: StructureCupTreeRoundReadDto,
  t: DynamicTranslate,
): string {
  return (
    round.name?.trim() ||
    t('fiche.operational.production.cupRoundFallbackName', {
      roundNumber: round.cupTreeRoundNumber,
    })
  );
}

function parallelMaterializeCompanionRounds(
  stage: StructureStageHubSummary,
  primary: StructureCupTreeRoundReadDto | null,
): StructureCupTreeRoundReadDto[] {
  if (primary == null) {
    return [];
  }
  const rounds = stage.cupTreeRounds ?? [];
  return rounds
    .filter(
      (row) =>
        row.cupTreeRoundNumber !== primary.cupTreeRoundNumber &&
        row.materializeCommandEnabled &&
        row.materializeEligibleCount > 0,
    )
    .sort(compareCupTreeRoundRows);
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
    return resolveMonoRoundCupLabel(stage, t);
  }

  const creatableNumber = materialize.creatableRoundCupTreeRoundNumber;
  const primary =
    creatableNumber == null
      ? null
      : rounds.find((row) => row.cupTreeRoundNumber === creatableNumber);

  const names: string[] = [];
  if (primary) {
    names.push(roundDisplayName(primary, t));
    for (const companion of parallelMaterializeCompanionRounds(
      stage,
      primary,
    )) {
      const label = roundDisplayName(companion, t);
      if (!names.includes(label)) {
        names.push(label);
      }
    }
  } else if (rounds.length === 1) {
    names.push(roundDisplayName(rounds[0]!, t));
  }

  if (names.length === 0) {
    return resolveMonoRoundCupLabel(stage, t);
  }
  return joinRoundNames(names, t);
}

export function cupCreatableRoundHasMaterializedMatches(
  stage: StructureStageHubSummary,
  materialize: StructureMaterialize,
): boolean {
  const rounds = stage.cupTreeRounds ?? [];
  if (rounds.length === 0) {
    return materialize.materializedCount > 0;
  }

  const creatableNumber = materialize.creatableRoundCupTreeRoundNumber;
  const primary =
    creatableNumber == null
      ? rounds.length === 1
        ? rounds[0]
        : null
      : rounds.find((row) => row.cupTreeRoundNumber === creatableNumber);

  if (primary == null) {
    return false;
  }
  return (primary.materializedMatchSlotCount ?? 0) > 0;
}

export type CupMaterializeButtonCopy = {
  label: string;
  hint: string | null;
  accessibleName: string;
};

export function resolveCupMaterializeButtonCopy(
  stage: StructureStageHubSummary,
  materialize: StructureMaterialize,
  tActions: TFunction<'actions'>,
  tStructure: DynamicTranslate,
): CupMaterializeButtonCopy {
  const complete = cupCreatableRoundHasMaterializedMatches(stage, materialize);
  const label = complete
    ? tActions('MaterializeCupTileComplete')
    : tActions('MaterializeCupTileCreate');
  const multiRound = cupMatchProductionShowsPerRoundBreakdown(stage);
  const hint = multiRound
    ? resolveCupMaterializeCreatableRoundNames(stage, materialize, tStructure)
    : null;
  const accessibleName =
    hint != null && hint.length > 0
      ? tActions('MaterializeCupTileAccessibleName', { label, hint })
      : label;
  return { label, hint, accessibleName };
}

export function showsCupEntryPairsPrerequisiteGauge(
  stage: StructureStageHubSummary,
): boolean {
  return (
    stage.matchProductionPresentation?.prerequisiteGauge?.messageCode ===
    'PrerequisiteCupEntryRound'
  );
}

export function shouldShowCupEntryMaterializedMatchesStartAlert(
  stage: StructureStageHubSummary,
): boolean {
  if (stage.status !== 'Ready' || stage.formatKind !== 'Cup') {
    return false;
  }
  if (showsCupEntryPairsPrerequisiteGauge(stage)) {
    return false;
  }
  const transition = stage.lifecycle?.transition;
  if (transition?.code !== 'StartStage' || transition.enabled) {
    return false;
  }
  return transition.disabledReasonCode === 'IncompleteEntryRound';
}
