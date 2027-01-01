import type { ReactNode } from 'react';
import { useMemo } from 'react';
import type {
  StageSchematic,
  StructureEntry,
  StructureFormatKind,
  StructureInboundComposition,
  StructureResolutionOccupant,
  StructureBlockedInboundReason,
} from '../../../types';
import type { CompositionQualifierFeedGroup } from '../../../model/structure/composition/structureCompositionQualifierFeeds';
import { CompositionQualifierRuleRow } from './CompositionQualifierRuleRow';
import { FeedGroupPhaseHead } from './FeedGroupPhaseHead';
import { announcedArrival } from '../../../model/structure/composition/inboundSourceState';
import { inboundSeatsForFeedRule } from '../../../model/structure/composition/structureCompositionInboundHub';
import { qualifierSeatShowUnplacedOpacity } from '../../../model/structure/composition/qualifierSeatPresentation';
import type { EntryPlaceProjection } from '../../../model/structure/draw/structureEntryPlacementProjection';
import { useStructureCascadeReplace } from '../resolution/structureCascadeReplaceContext';
import { useStructureResolutionRelease } from '../resolution/structureResolutionReleaseContext';
import {
  buildStructureResolutionOccupantIndex,
  lookupListedResolutionOccupant,
} from '../../../model/structure/resolution/structureResolutionOccupants';

export function CompositionQualifiersPanel({
  groups,
  inboundComposition,
  entries,
  formatKind,
  entryPlaceProjections,
  schematic,
  resolutionOccupants,
  onViewPhase,
  renderGroupAction,
  renderSourceState,
  destinationStageId,
  teamReasonsByFeedKey,
  onViewPlace,
}: {
  groups: CompositionQualifierFeedGroup[];
  inboundComposition: StructureInboundComposition | null | undefined;
  entries: readonly StructureEntry[];
  formatKind: StructureFormatKind | null | undefined;
  entryPlaceProjections: ReadonlyMap<string, EntryPlaceProjection>;
  schematic: StageSchematic | null | undefined;
  resolutionOccupants?: StructureResolutionOccupant[] | null;
  onViewPhase?: (peerId: string) => void;
  renderGroupAction?: (group: CompositionQualifierFeedGroup) => ReactNode;
  renderSourceState?: (sourceStageId: string) => ReactNode;
  destinationStageId?: string;
  teamReasonsByFeedKey?: ReadonlyMap<string, StructureBlockedInboundReason[]>;
  onViewPlace?: (slotKey: string) => void;
}) {
  const cascade = useStructureCascadeReplace();
  const release = useStructureResolutionRelease();
  const resolutionIndex = useMemo(
    () => buildStructureResolutionOccupantIndex(resolutionOccupants),
    [resolutionOccupants],
  );
  const entryById = new Map(entries.map((entry) => [entry.entryId, entry]));
  return (
    <div className="structure-composition-qualifiers">
      <ul className="structure-flux-groups">
        {groups.map((group) => (
          <li key={group.peerId} className="structure-flux-group">
            <FeedGroupPhaseHead
              group={group}
              onViewPhase={onViewPhase}
              renderGroupAction={renderGroupAction}
              state={renderSourceState?.(group.peerId)}
            />
            <ul className="structure-feed-group__rules">
              {group.rules.flatMap((rule) => {
                const inboundRule = inboundComposition?.rules.find(
                  (row) => row.feedKey === rule.key,
                );
                const seats =
                  rule.hubSeats ??
                  inboundSeatsForFeedRule(
                    inboundComposition,
                    {
                      uiFeedKey: rule.key,
                      sourceStageId: group.peerId,
                      qualPathOrder: rule.qualPathOrder,
                      progressionPairKey: rule.progressionPairKey,
                      progressionOutcome: rule.progressionOutcome,
                    },
                    rule.volume,
                  );
                return seats.map((seat, seatIndex) => {
                  const shownEntryId =
                    announcedArrival(
                      inboundRule,
                      teamReasonsByFeedKey?.get(rule.key),
                    )?.entryId ?? seat.entryId;
                  const entry = shownEntryId
                    ? entryById.get(shownEntryId)
                    : undefined;
                  const showUnplacedOpacity = qualifierSeatShowUnplacedOpacity(
                    formatKind,
                    seat,
                    entry,
                  );
                  const listedResolution = shownEntryId
                    ? lookupListedResolutionOccupant(
                        resolutionIndex,
                        shownEntryId,
                      )
                    : null;

                  return (
                    <li
                      key={`${rule.key}-${seatIndex}`}
                      className={[
                        'structure-feed-group__rule-line',
                        'structure-composition-qualifiers__rule-line--after',
                        showUnplacedOpacity
                          ? 'structure-composition-qualifiers__rule-line--unplaced'
                          : null,
                      ]
                        .filter(Boolean)
                        .join(' ')}
                    >
                      <CompositionQualifierRuleRow
                        rule={rule}
                        seat={seat}
                        entry={entry}
                        inboundRule={inboundRule}
                        schematic={schematic}
                        entryPlaceProjections={entryPlaceProjections}
                        listedResolution={listedResolution}
                        onReplace={cascade?.requestReplace}
                        onRelease={release?.requestRelease}
                        destinationStageId={destinationStageId}
                        blockedReasons={teamReasonsByFeedKey?.get(rule.key)}
                        onViewPlace={onViewPlace}
                      />
                    </li>
                  );
                });
              })}
            </ul>
          </li>
        ))}
      </ul>
    </div>
  );
}
