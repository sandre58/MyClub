import type { ReactElement } from 'react';
import { useTranslation } from 'react-i18next';
import type { SchematicCase, StageSchematic } from '../../../types';
import type { ManualPlacementStage } from '../../../model/structure/draw/manualPlacementUi';
import '../phase-schematic.css';
import type { SwissCurrentRoundPairs } from '../../../model/structure/schematic/swissCurrentRoundPairs';
import type { StructureResolutionOccupantIndex } from '../../../model/structure/resolution/structureResolutionOccupants';
import type { CupPairProductionState } from '../../../model/structure/schematic/cupSchematicColumns';
import { CupSchematic } from './CupSchematic';
import {
  ChampionshipSchematic,
  GroupsSchematic,
  SwissSchematic,
} from './SchematicFlowFormats';

export type {
  CupPairOrdinalState,
  CupPairProductionState,
} from '../../../model/structure/schematic/cupSchematicColumns';

/**
 * Phase form schematic driven by StageSchematic DTO.
 * One shared slot design (SlotBox) across formats; only the layout is format-driven.
 * `terminal` = the phase has no outgoing progression (trophy allowed on Cup).
 */
export function PhaseSchematic({
  schematic,
  terminal = false,
  /**
   * Competitive cup rounds when schematic.cupShape is absent (legacy hint).
   * Ignored when schematic.cupShape.roundCount is set.
   */
  cupRoundCount,
  cupPairProductionStates,
  /** Server resolution freshness for schematic places. */
  resolutionIndex,
  /** Cup manual placement — click a place to open the shared dialog. */
  onPlaceActivate,
  /** Groups manual placement — click a place or remove seat. */
  onGroupPlaceActivate,
  /** Server stage actions. Groups clicks require AssignEntryToGroup / ClearEntryFromGroup. */
  groupActions,
  manualPlacementStages,
  swissCurrentRoundPairs: swissCurrentRoundPairsProjection,
}: {
  schematic: StageSchematic;
  terminal?: boolean;
  cupRoundCount?: number | null;
  cupPairProductionStates?: Readonly<Record<string, CupPairProductionState>>;
  resolutionIndex?: StructureResolutionOccupantIndex | null;
  onPlaceActivate?: (place: SchematicCase) => void;
  onGroupPlaceActivate?: (place: SchematicCase) => void;
  groupActions?: readonly string[];
  manualPlacementStages?: readonly ManualPlacementStage[];
  /**
   * Undefined: keep default Swiss grid (no round, matches loading/error).
   * Null: inconsistent pair data — fall back to default grid.
   */
  swissCurrentRoundPairs?: SwissCurrentRoundPairs | null;
}): ReactElement {
  const { t } = useTranslation(['regulation', 'structure']);
  const format = schematic.formatKind;

  if (format === 'Groups') {
    return (
      <GroupsSchematic
        schematic={schematic}
        t={t}
        resolutionIndex={resolutionIndex}
        onActivate={onGroupPlaceActivate}
        groupActions={groupActions}
      />
    );
  }

  if (format === 'Cup') {
    return (
      <CupSchematic
        schematic={schematic}
        t={t}
        terminal={terminal}
        competitiveRoundHint={
          schematic.cupShape?.roundCount ?? cupRoundCount ?? null
        }
        cupPairProductionStates={cupPairProductionStates}
        resolutionIndex={resolutionIndex}
        onPlaceActivate={onPlaceActivate}
        manualPlacementStages={manualPlacementStages}
      />
    );
  }

  if (format === 'Championship') {
    return (
      <ChampionshipSchematic
        schematic={schematic}
        t={t}
        resolutionIndex={resolutionIndex}
      />
    );
  }

  if (format === 'Swiss') {
    return (
      <SwissSchematic
        schematic={schematic}
        t={t}
        resolutionIndex={resolutionIndex}
        currentRoundPairs={swissCurrentRoundPairsProjection}
        cupPairProductionStates={cupPairProductionStates}
        onPlaceActivate={onPlaceActivate}
        manualPlacementStages={manualPlacementStages}
      />
    );
  }

  return (
    <div
      className="regulation-schematic"
      aria-label={t('regulation:schematic.championship', { teams: 0 })}
    />
  );
}
