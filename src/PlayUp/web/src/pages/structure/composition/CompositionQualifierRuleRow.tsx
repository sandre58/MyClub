import { useTranslation } from 'react-i18next';

import type {
  StructureBlockedInboundReason,
  StructureEntry,
  StructureFormatKind,
  StructureInboundFeedRule,
  StageSchematic,
} from '../../../types';
import type { CompositionQualifierRule } from '../../../model/structure/composition/structureCompositionQualifierFeeds';
import type { InboundFeedSlotView } from '../../../model/structure/composition/structureCompositionInboundHub';
import { CompositionQualifierRuleLabel } from './CompositionQualifierRuleLabel';
import { InboundTeamReasons } from './InboundTeamReasons';
import { StructurePhaseTeamLine } from './StructurePhaseTeamLine';
import { structurePhaseTeamFreshnessAction } from './structurePhaseTeamFreshnessAction';
import { announcedArrival } from '../../../model/structure/composition/inboundSourceState';
import { qualifierSeatPlaceLabel } from '../../../model/structure/composition/compositionQualifierSeatPlaceLabel';
import {
  placedHintShortPlace,
  type EntryPlaceProjection,
} from '../../../model/structure/draw/structureEntryPlacementProjection';
import type { StructureResolutionOccupant } from '../../../types';

export function CompositionQualifierRuleRow({
  rule,
  seat,
  entry,
  inboundRule,
  schematic,
  entryPlaceProjections,
  listedResolution,
  onReplace,
  onRelease,
  sourcePhaseName,
  sourcePhaseFormatKind,
  destinationStageId,
  blockedReasons,
  onViewPlace,
}: {
  rule: CompositionQualifierRule;
  seat: InboundFeedSlotView;
  entry: StructureEntry | undefined;
  inboundRule: StructureInboundFeedRule | undefined;
  schematic: StageSchematic | null | undefined;
  entryPlaceProjections: ReadonlyMap<string, EntryPlaceProjection>;
  listedResolution: {
    occupant: StructureResolutionOccupant | null;
    multiplePlacements: boolean;
  } | null;
  onReplace?: (occupant: StructureResolutionOccupant) => void;
  onRelease?: (occupant: StructureResolutionOccupant) => void;
  sourcePhaseName?: string | null;
  sourcePhaseFormatKind?: StructureFormatKind | null;
  destinationStageId?: string;
  /** Reasons that keep the expected team out of its place. */
  blockedReasons?: readonly StructureBlockedInboundReason[];
  onViewPlace?: (slotKey: string) => void;
}) {
  const { t } = useTranslation('structure');
  const placedInPhase = seat.placed;
  const placeLabel = qualifierSeatPlaceLabel({
    seat,
    inboundRule,
    schematic,
    entryPlaceProjections,
  });
  const entryProjection =
    entry != null ? entryPlaceProjections.get(entry.entryId) : undefined;
  const placedHintShort =
    placedInPhase && entryProjection
      ? placedHintShortPlace(entryProjection)
      : placedInPhase
        ? (placeLabel?.trim() ?? null)
        : null;

  const arrival = announcedArrival(inboundRule);
  const teamName =
    seat.teamName ??
    (seat.resolved ? null : arrival?.displayName) ??
    entry?.displayName ??
    t('manualPlacement.unknownTeam');
  const staleWithReplacement =
    listedResolution?.occupant?.state === 'Perime' &&
    listedResolution.occupant.cascadeReplaceable;
  const shownReasons = (blockedReasons ?? []).filter(
    (reason) => !(reason.code === 'SlotResultChanged' && staleWithReplacement),
  );

  const teamLineProps =
    seat.resolved || arrival
      ? {
          layout: 'qualifierHint' as const,
          displayName: teamName,
          logoMediaId: entry?.logoMediaId,
          primaryColor: entry?.primaryColor,
          withdrawn: entry?.status === 'Withdrawn',
          ineligible: entry != null && entry.status !== 'Active',
          placed: placedInPhase && !arrival,
          arrivalState: arrival?.state ?? null,
          placedPlaceLabel: placeLabel,
          placedHintShortPlace: placedHintShort,
          resolutionOccupant: listedResolution?.occupant ?? null,
          multiplePlacements: listedResolution?.multiplePlacements ?? false,
          entryName: teamName,
          onReplace,
          onRelease,
          omitFreshnessAction: true,
        }
      : {
          layout: 'qualifierHint' as const,
          displayName: '',
          pending: true,
          pendingLabel: t('composition.qualifiers.unresolved'),
          placed: placedInPhase,
          placedPlaceLabel: placeLabel,
          placedHintShortPlace: placedHintShort,
          omitFreshnessAction: true,
        };

  const freshnessAction = structurePhaseTeamFreshnessAction(teamLineProps);

  const ruleStack = (
    <div className="structure-composition-qualifiers__rule-stack">
      <div className="structure-composition-qualifiers__rule-primary">
        <CompositionQualifierRuleLabel
          rule={rule}
          sourcePhaseName={sourcePhaseName}
          sourcePhaseFormatKind={sourcePhaseFormatKind}
        />
      </div>
      <StructurePhaseTeamLine {...teamLineProps} />
      {shownReasons.length > 0 ? (
        <InboundTeamReasons
          reasons={shownReasons}
          destinationStageId={destinationStageId ?? ''}
          schematic={schematic}
          onViewPlace={onViewPlace}
        />
      ) : null}
    </div>
  );

  if (freshnessAction == null) {
    return ruleStack;
  }

  return (
    <div className="structure-composition-qualifiers__rule-grid">
      {ruleStack}
      <div className="structure-entries__action">{freshnessAction}</div>
    </div>
  );
}
