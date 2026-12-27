import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { AlreadyPlacedStatus } from '../../../playup-ui/components/AlreadyPlacedStatus';
import { TeamCrest } from '../../../playup-ui/TeamCrest';
import '../phase-schematic.css';
import {
  groupsSchematicEntryAt,
  type GroupsSchematicEntry,
  type GroupsSchematicGroup,
} from '../../../model/structure/schematic/groupsSchematic';

function placedAria(entry: GroupsSchematicEntry, labels: PlacedLabels): string {
  const already = `${entry.displayName}, ${labels.alreadyPlaced}`;
  return entry.origin === 'Manual'
    ? `${already}, ${labels.originManualHint}`
    : already;
}

/**
 * Groups × teams schematic. Empty seats are dashed ghosts.
 * The phase sheet passes `renderSeat` so feed labels stay on the source cases.
 */
type PlacedLabels = {
  alreadyPlaced: string;
  originManualHint: string;
};

export function GroupsSchematicView({
  groups,
  ariaLabel,
  ghostLabel,
  renderSeat,
  seatSummary,
  placedLabels,
  layout = 'groups',
}: {
  groups: readonly GroupsSchematicGroup[];
  ariaLabel?: string;
  ghostLabel?: string;
  renderSeat?: (
    group: GroupsSchematicGroup,
    seat: number,
  ) => ReactNode | undefined;
  /** Phase sheet pool counter. Omitted by the draw dialog. */
  seatSummary?: (group: GroupsSchematicGroup) => string | null;
  /** Cup pin copy. Omitted by the phase sheet, which does not carry draw origin. */
  placedLabels?: PlacedLabels;
  /** Swiss pair cards: one row per pairing (A vs B). */
  layout?: 'groups' | 'pairs';
}) {
  const { t: tDraw } = useTranslation('draw');
  const vsLabel = tDraw('vs');
  const pairLayout = layout === 'pairs';

  function renderSeatCell(group: GroupsSchematicGroup, seat: number) {
    const custom = renderSeat?.(group, seat);
    if (custom != null) {
      return custom;
    }
    const entry = groupsSchematicEntryAt(group, seat);
    if (!entry) {
      return (
        <span className="schematic-slot schematic-slot--full schematic-slot--empty">
          {ghostLabel ? (
            <span className="schematic-slot__primary">{ghostLabel}</span>
          ) : null}
        </span>
      );
    }
    const pinned =
      placedLabels != null && entry.origin != null && entry.origin !== 'Draw';
    return (
      <span
        className="schematic-slot schematic-slot--full"
        {...(pinned ? { 'aria-label': placedAria(entry, placedLabels) } : {})}
      >
        <span className="schematic-slot__body">
          <TeamCrest
            name={entry.displayName}
            logoMediaId={entry.logoMediaId}
            primaryColor={entry.primaryColor}
            size="sm"
            className="schematic-slot__crest"
          />
          <span className="schematic-slot__copy">
            <span className="schematic-slot__name-row">
              <span
                className={
                  pinned
                    ? 'schematic-slot__primary structure-draw-slot__name--placed'
                    : 'schematic-slot__primary'
                }
              >
                {entry.displayName}
              </span>
              {pinned ? (
                <AlreadyPlacedStatus label={placedLabels.alreadyPlaced} />
              ) : null}
            </span>
          </span>
        </span>
      </span>
    );
  }

  return (
    <div
      className={
        pairLayout
          ? 'regulation-schematic regulation-schematic--groups regulation-schematic--pairs'
          : 'regulation-schematic regulation-schematic--groups'
      }
      role="group"
      {...(ariaLabel ? { 'aria-label': ariaLabel } : {})}
    >
      <div
        className={
          pairLayout
            ? 'regulation-schematic__cards regulation-schematic__cards--pairs'
            : 'regulation-schematic__cards'
        }
      >
        {groups.map((group, index) => {
          const seatCount = Math.max(group.capacity, group.entries.length);
          const summary = seatSummary?.(group);
          const showCardHead = group.name.trim().length > 0 || summary != null;
          const isPairCard =
            pairLayout && group.name.trim().length === 0 && seatCount >= 2;

          return (
            <div
              key={group.id || `group-${index}`}
              className={
                isPairCard
                  ? 'regulation-schematic__card regulation-schematic__card--pair'
                  : `regulation-schematic__card regulation-schematic__card--${index % 4}`
              }
            >
              {showCardHead ? (
                <div className="regulation-schematic__card-head">
                  {group.name.trim().length > 0 ? (
                    <span className="regulation-schematic__card-label">
                      {group.name}
                    </span>
                  ) : null}
                  {summary ? (
                    <span className="regulation-schematic__card-feed">
                      {summary}
                    </span>
                  ) : null}
                </div>
              ) : null}
              {isPairCard ? (
                <div className="regulation-schematic__pair-row">
                  <div className="regulation-schematic__pair-seat">
                    {renderSeatCell(group, 0)}
                  </div>
                  <span
                    className="regulation-schematic__pair-vs"
                    aria-hidden="true"
                  >
                    {vsLabel}
                  </span>
                  <div className="regulation-schematic__pair-seat">
                    {renderSeatCell(group, 1)}
                  </div>
                </div>
              ) : (
                <ul className="regulation-schematic__card-slots">
                  {Array.from({ length: seatCount }, (_, seat) => {
                    const custom = renderSeat?.(group, seat);
                    if (custom != null) {
                      return <li key={`${group.id}-seat-${seat}`}>{custom}</li>;
                    }
                    const entry = groupsSchematicEntryAt(group, seat);
                    if (!entry) {
                      return (
                        <li
                          key={`${group.id}-ghost-${seat}`}
                          className="schematic-slot schematic-slot--full schematic-slot--empty"
                        >
                          {ghostLabel ? (
                            <span className="schematic-slot__primary">
                              {ghostLabel}
                            </span>
                          ) : null}
                        </li>
                      );
                    }
                    const pinned =
                      placedLabels != null &&
                      entry.origin != null &&
                      entry.origin !== 'Draw';
                    return (
                      <li
                        key={`${group.id}-${entry.id}-${seat}`}
                        className="schematic-slot schematic-slot--full"
                        {...(pinned
                          ? { 'aria-label': placedAria(entry, placedLabels) }
                          : {})}
                      >
                        <span className="schematic-slot__body">
                          <TeamCrest
                            name={entry.displayName}
                            logoMediaId={entry.logoMediaId}
                            primaryColor={entry.primaryColor}
                            size="sm"
                            className="schematic-slot__crest"
                          />
                          <span className="schematic-slot__copy">
                            <span className="schematic-slot__name-row">
                              <span
                                className={
                                  pinned
                                    ? 'schematic-slot__primary structure-draw-slot__name--placed'
                                    : 'schematic-slot__primary'
                                }
                              >
                                {entry.displayName}
                              </span>
                              {pinned ? (
                                <AlreadyPlacedStatus
                                  label={placedLabels.alreadyPlaced}
                                />
                              ) : null}
                            </span>
                          </span>
                        </span>
                      </li>
                    );
                  })}
                </ul>
              )}
            </div>
          );
        })}
      </div>
    </div>
  );
}
