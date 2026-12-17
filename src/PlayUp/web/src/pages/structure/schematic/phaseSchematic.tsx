import type { CSSProperties, ReactElement, ReactNode } from 'react';
import { useId, useLayoutEffect, useMemo, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { DynamicTranslate } from '../../../i18n/dynamicTranslate';
import type {
  SchematicCase,
  SchematicConnection,
  SchematicFeedOrigin,
  SchematicFeedWire,
  SelectionMode,
  StageSchematic,
} from '../../../types';
import type { ManualPlacementStage } from '../draw/manualPlacementUi';
import { TeamCrest } from '../../../playup-ui/TeamCrest';
import { Tooltip } from '@myclub/design-system';
import {
  ArrowRightIcon,
  DrawPendingIcon,
  PersonIcon,
  TrophyIcon,
  WithdrawIcon,
} from '../../../playup-ui/icons/contentIcons';
import { compareBracketPairKeys } from '../structureNaturalCompare';
import { placeChromeLabel } from '../draw/structurePlaceLabel';
import { resolveManualPlaceModeForFormat } from '../draw/manualPlacementUi';
import { isSchematicPlacePlaceable } from './schematicPlaceable';
import {
  groupSeatCounter,
  resolveGroupSeatInteraction,
} from '../draw/manualGroupPlacementUi';
import '../phase-schematic.css';

import {
  cupColumnYsWithHeaderOffset,
  cupMetrics,
  measureCupMultiSize,
  type CupLayoutMetrics,
} from './cupSchematicCupMetrics';
import {
  buildOrthoFeedWirePath,
  cupPairJunctionX,
  cupPairOrdinalAnchorX,
  cupPairOrdinalFontTier,
  cupSchematicPairOrdinalShortLabel,
  cupPairWireExitEndX,
  cupPairExitWireLength,
  cupSlotWireStartX,
  cupTerminalWireEndX,
  resolveFeedWireSourceAnchor,
  resolveFeedWireSourceColumn,
  resolveFeedWireTargetAnchor,
  CUP_SLOT_WIRE_INSET,
} from './cupSchematicFeedWireGeometry';
import {
  buildThirdPlaceLayout,
  measureThirdPlaceBlockHeight,
  peelThirdPlaceColumn,
} from './cupSchematicThirdPlace';
import {
  competitiveRoundCountFromSchematic,
  displayCupRoundLabel,
} from './cupRoundDisplayLabel';
import { GroupsSchematicView } from './GroupsSchematicView';
import { groupsSchematicFromStageSchematic } from './groupsSchematic';
import type { SwissCurrentRoundPairs } from './swissCurrentRoundPairs';
import { swissEntryRoundLayout } from './swissEntryRoundLayout';
import { useStructureCascadeReplace } from '../resolution/structureCascadeReplaceContext';
import { useStructureResolutionRelease } from '../resolution/structureResolutionReleaseContext';
import { StructureResolutionFreshnessBadge } from '../resolution/StructureResolutionFreshnessBadge';
import {
  lookupSchematicCaseResolutionOccupant,
  type StructureResolutionOccupantIndex,
} from '../resolution/structureResolutionOccupants';
import { buildSchematicCaseTooltipModel } from './phaseSchematicTooltip';

type SchematicDensity = 'full' | 'crest' | 'compact';

type PairLabel = {
  pairKey: string;
  matchNumber?: number;
};

/** Overlay from Structure materialize read (Cup only). */
export type CupPairProductionState = 'eligible' | 'incomplete';

/** Wire ordinal styling — materialized from schematic connection overlay. */
export type CupPairOrdinalState = CupPairProductionState | 'materialized';

function isSchematicCaseWithdrawn(c?: SchematicCase | null): boolean {
  return c?.entry?.status === 'Withdrawn';
}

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
  placesPerGroup,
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
  placesPerGroup?: number | null;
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
        placesPerGroup={placesPerGroup}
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

function SchematicSlotWithdrawnMarker({ label }: { label: string }) {
  return (
    <Tooltip content={label}>
      <span
        className="schematic-slot__withdrawn-marker"
        role="img"
        aria-label={label}
      >
        <WithdrawIcon size="sm" aria-hidden="true" />
      </span>
    </Tooltip>
  );
}

/** Shared slot design: slot-key chrome and primary content; team only when there is no feed. */
function SlotBox({
  c,
  t,
  ghost,
  density = 'full',
  style,
  onActivate,
  resolutionIndex,
  groupActions = [],
  manualPlacementStages,
  cupEntryRoundOrder,
  formatKind,
}: {
  c?: SchematicCase | null;
  t: DynamicTranslate;
  ghost?: boolean;
  density?: SchematicDensity;
  style?: CSSProperties;
  onActivate?: (place: SchematicCase) => void;
  resolutionIndex?: StructureResolutionOccupantIndex | null;
  groupActions?: readonly string[];
  manualPlacementStages?: readonly ManualPlacementStage[];
  /** When set, cup multi-round defers visible winner-feed copy on later rounds. */
  cupEntryRoundOrder?: number;
  formatKind: string;
}) {
  const address = c ? placeChromeLabel(c.formPosition) : null;
  const rawLabels = c
    ? structureCaseLabels(c, t)
    : { primary: null as string | null, secondary: null as string | null };
  const hiddenWinnerFeedLabel =
    c && cupEntryRoundOrder != null
      ? cupSchematicHiddenWinnerFeedLabel(c, cupEntryRoundOrder, t)
      : null;
  const primary =
    hiddenWinnerFeedLabel && rawLabels.primary === hiddenWinnerFeedLabel
      ? null
      : rawLabels.primary;
  const secondary = rawLabels.secondary;
  const resolvedName =
    c?.assignment?.displayName?.trim() ||
    c?.assignment?.shortName?.trim() ||
    c?.entry?.displayName?.trim() ||
    null;
  const withdrawn = isSchematicCaseWithdrawn(c);
  // Solid chrome when the case shows a label (occupant or structural WhoFeeds).
  // Dashed `--empty` = blank cell only — not "no EntryId".
  const hasSurface = !!(primary || secondary);
  const groupInteraction =
    c?.formPosition.kind === 'GroupPlace'
      ? resolveGroupSeatInteraction(c, { actions: groupActions })
      : null;
  const canManualPlace =
    groupInteraction == null &&
    !!onActivate &&
    !!c &&
    !ghost &&
    resolveManualPlaceModeForFormat(c, manualPlacementStages, {
      formatKind,
    }) === 'editable';
  const groupInteractive =
    groupInteraction?.kind === 'place' || groupInteraction?.kind === 'edit';
  const interactive = canManualPlace || (!!onActivate && groupInteractive);
  const groupReason =
    groupInteraction && groupInteraction.kind !== 'none'
      ? t(`structure:groupPlacement.${groupInteraction.reasonKey}`)
      : null;
  const groupTipAddress =
    c?.formPosition.kind === 'GroupPlace'
      ? (() => {
          const name = c.formPosition.groupName?.trim();
          return name != null && name.length > 0
            ? t('structure:place.group', { name })
            : null;
        })()
      : null;
  const seatAddress = address ?? (c ? groupSeatAddress(c, t) : null);
  const groupManualTip =
    groupInteraction?.kind === 'place' || groupInteraction?.kind === 'edit';
  const nonPlaceableCupSlot =
    c?.formPosition.kind === 'CupSlot' && !isSchematicPlacePlaceable(c!);
  const swissStructuralFeed =
    formatKind === 'Swiss' &&
    (c?.feedOrigin?.kind === 'Qualification' ||
      c?.feedOrigin?.kind === 'Progression');
  const treeProgressionHint =
    !swissStructuralFeed && nonPlaceableCupSlot && !resolvedName
      ? t('structure:fiche.schematicTooltipTreeProgression')
      : null;
  const tipCanManualPlace =
    (canManualPlace || groupManualTip) && !nonPlaceableCupSlot;
  const tipAction = groupInteraction?.kind === 'locked' ? groupReason : null;
  const groupAccessibleName =
    groupInteractive && groupReason
      ? seatAddress
        ? t('structure:groupPlacement.seatName', {
            address: seatAddress,
            reason: groupReason,
          })
        : groupReason
      : null;
  const lockDescriptionId = useId();
  const showLockReason =
    !ghost && groupInteraction?.kind === 'locked' && groupReason != null;
  const className = [
    'schematic-slot',
    `schematic-slot--${density}`,
    hasSurface ? '' : 'schematic-slot--empty',
    ghost ? 'schematic-slot--ghost' : '',
    interactive ? 'schematic-slot--interactive' : '',
    withdrawn && resolvedName ? 'schematic-slot--withdrawn' : '',
  ]
    .filter(Boolean)
    .join(' ');

  const emptyNonPlaceableCup =
    !swissStructuralFeed && nonPlaceableCupSlot && !resolvedName;
  const constructionPathLabel =
    emptyNonPlaceableCup ||
    !(
      c?.feedOrigin?.kind === 'Qualification' ||
      c?.feedOrigin?.kind === 'Progression'
    )
      ? null
      : feedOriginLabel(c.feedOrigin, t);

  const tip =
    !ghost && c
      ? buildSchematicCaseTooltip({
          address: groupTipAddress ?? address,
          primary: emptyNonPlaceableCup ? null : primary,
          resolvedName,
          constructionPathLabel,
          feed: emptyNonPlaceableCup ? null : c.feedOrigin,
          crest: c.assignment
            ? {
                logoMediaId: c.assignment.logoMediaId,
                primaryColor: c.assignment.primaryColor,
              }
            : null,
          canManualPlace: tipCanManualPlace,
          action: tipAction,
          treeProgressionHint,
          entryWithdrawn: withdrawn,
          t,
        })
      : null;

  // Cup absolute hosts need the slot to fill the tip wrapper; flow formats
  // (Champ width:100%, Groups) must keep CSS min-height: 2rem.
  const cupAbsolute = style?.position === 'absolute';
  const fillStyle: CSSProperties | undefined = cupAbsolute
    ? { width: '100%', height: '100%', minHeight: 0 }
    : undefined;

  // Crest when case primary is the resolved participant (Draw, Direct).
  const showTeamCrest = !!resolvedName && !!primary && primary === resolvedName;
  const showSlotCrest = density === 'full' && showTeamCrest;
  const pendingConstructionLabel = !!(primary && !resolvedName);
  const primaryClassName = [
    'schematic-slot__primary',
    pendingConstructionLabel ? 'schematic-slot__primary--pending' : '',
    withdrawn ? 'schematic-slot__primary--withdrawn' : '',
  ]
    .filter(Boolean)
    .join(' ');
  const slotResolutionOccupant = lookupSchematicCaseResolutionOccupant(
    resolutionIndex,
    c?.formPosition ?? { kind: 'RosterPlace' },
    c?.assignment?.entryId ?? c?.entry?.entryId ?? null,
  );
  const cascade = useStructureCascadeReplace();
  const release = useStructureResolutionRelease();
  const withdrawnBadgeLabel = t('teams:withdrawnBadge');
  const showFullBody =
    density === 'full' && (primary || showSlotCrest || !!hiddenWinnerFeedLabel);
  const freshnessBadge = slotResolutionOccupant ? (
    <span className="schematic-slot__freshness">
      <StructureResolutionFreshnessBadge
        occupant={slotResolutionOccupant}
        entryName={resolvedName}
        manualPlacementHint={canManualPlace}
        onReplace={cascade?.requestReplace}
        onRelease={release?.requestRelease}
      />
    </span>
  ) : null;
  const freshnessInNameRow =
    density === 'full' && !!primary && !!freshnessBadge;
  const slotInner = (
    <>
      {density === 'crest' && showTeamCrest ? (
        <TeamCrest
          name={resolvedName!}
          logoMediaId={c?.assignment?.logoMediaId}
          primaryColor={c?.assignment?.primaryColor}
          size="sm"
        />
      ) : null}
      {density === 'full' && address ? (
        <span className="schematic-slot__address">{address}</span>
      ) : null}
      {showFullBody || freshnessBadge ? (
        <span className="schematic-slot__body">
          {showFullBody && showSlotCrest ? (
            <TeamCrest
              name={resolvedName!}
              logoMediaId={c?.assignment?.logoMediaId}
              primaryColor={c?.assignment?.primaryColor}
              size="sm"
              className="schematic-slot__crest"
            />
          ) : null}
          {showFullBody ? (
            <span className="schematic-slot__copy">
              {primary ? (
                <span className="schematic-slot__name-row">
                  <span className={primaryClassName}>{primary}</span>
                  {withdrawn && resolvedName ? (
                    <SchematicSlotWithdrawnMarker label={withdrawnBadgeLabel} />
                  ) : null}
                  {freshnessInNameRow ? freshnessBadge : null}
                </span>
              ) : null}
              {hiddenWinnerFeedLabel ? (
                <span className="ds-visually-hidden">
                  {hiddenWinnerFeedLabel}
                </span>
              ) : null}
              {secondary && secondary !== primary ? (
                <span className="schematic-slot__secondary">{secondary}</span>
              ) : null}
              {c?.excess ? (
                <span className="schematic-slot__secondary">
                  {t('structure:groupPlacement.excess')}
                </span>
              ) : null}
              {c?.outsideComposition ? (
                <span className="schematic-slot__secondary">
                  {t('structure:groupPlacement.outsideComposition')}
                </span>
              ) : null}
            </span>
          ) : null}
          {freshnessBadge && !freshnessInNameRow ? freshnessBadge : null}
        </span>
      ) : null}
    </>
  );

  const shellStyle: CSSProperties | undefined = interactive
    ? {
        ...((tip ? fillStyle : style) ?? {}),
        position:
          (tip ? fillStyle : style)?.position === 'absolute'
            ? 'absolute'
            : 'relative',
      }
    : tip
      ? fillStyle
      : style;
  const slotDataKey = c?.formPosition.slotKey?.trim();
  const slot = interactive ? (
    <div
      className={className}
      style={shellStyle}
      {...(slotDataKey ? { 'data-slot-key': slotDataKey } : {})}
    >
      <button
        type="button"
        className="schematic-slot__hit"
        aria-label={(() => {
          if (groupAccessibleName) {
            return groupAccessibleName;
          }
          const parts = [address, hiddenWinnerFeedLabel].filter(Boolean);
          if (parts.length > 0) {
            return parts.join(' · ');
          }
          return c!.formPosition.slotKey ?? undefined;
        })()}
        onClick={() => onActivate?.(c!)}
      />
      {slotInner}
    </div>
  ) : (
    <span
      className={className}
      style={shellStyle}
      aria-hidden={ghost || undefined}
      tabIndex={showLockReason ? 0 : undefined}
      aria-describedby={showLockReason ? lockDescriptionId : undefined}
      {...(slotDataKey ? { 'data-slot-key': slotDataKey } : {})}
    >
      {slotInner}
    </span>
  );
  const lockDescription = showLockReason ? (
    <span id={lockDescriptionId} className="ds-visually-hidden">
      {groupReason}
    </span>
  ) : null;

  if (!tip) {
    return (
      <>
        {slot}
        {lockDescription}
      </>
    );
  }

  // Geometry host OUTSIDE the DS Tooltip trigger — otherwise Cup absolute
  // top/height land on an inner node and slots collapse / drift vs wires.
  return (
    <span className="schematic-slot-tip" style={style}>
      <Tooltip
        content={tip}
        side="top"
        activation={interactive ? 'long-press' : 'auto'}
      >
        {slot}
      </Tooltip>
      {lockDescription}
    </span>
  );
}

/** Group seat address: group label and 1-based place index. */
function groupSeatAddress(
  place: SchematicCase,
  t: DynamicTranslate,
): string | null {
  if (place.formPosition.kind !== 'GroupPlace') {
    return null;
  }
  const name = place.formPosition.groupName?.trim();
  const group =
    name != null && name.length > 0
      ? t('structure:place.group', { name })
      : null;
  const index =
    place.formPosition.index != null ? String(place.formPosition.index) : null;
  const address = [group, index].filter(Boolean).join(' · ');
  return address.length > 0 ? address : null;
}

/** Structured DS Tooltip body for a schematic case (all formats). */
function buildSchematicCaseTooltip(
  args: Parameters<typeof buildSchematicCaseTooltipModel>[0],
): ReactNode {
  const model = buildSchematicCaseTooltipModel(args);
  if (!model) return null;

  const OriginIcon =
    model.origin?.kind === 'draw'
      ? DrawPendingIcon
      : model.origin?.kind === 'affectation'
        ? PersonIcon
        : ArrowRightIcon;

  return (
    <div className="schematic-case-tip">
      {model.address ? (
        <p className="schematic-case-tip__address">{model.address}</p>
      ) : null}
      {model.subject ? (
        <div className="schematic-case-tip__subject">
          {model.subject.kind === 'team' ? (
            <TeamCrest
              name={model.subject.name}
              logoMediaId={model.subject.logoMediaId}
              primaryColor={model.subject.primaryColor}
              size="sm"
              className="schematic-case-tip__crest"
            />
          ) : null}
          <p
            className={
              model.subject.kind === 'label'
                ? 'schematic-case-tip__primary'
                : 'schematic-case-tip__subject-name'
            }
          >
            {model.subject.name}
          </p>
        </div>
      ) : null}
      {model.withdrawnTeamRow ? (
        <div className="schematic-case-tip__subject">
          <TeamCrest
            name={model.withdrawnTeamRow.name}
            logoMediaId={model.withdrawnTeamRow.logoMediaId}
            primaryColor={model.withdrawnTeamRow.primaryColor}
            size="sm"
            className="schematic-case-tip__crest"
          />
          <p className="schematic-case-tip__subject-name">
            {model.withdrawnTeamRow.name}
          </p>
        </div>
      ) : null}
      {model.withdrawnNotice ? (
        <p className="schematic-case-tip__withdrawn">
          <WithdrawIcon
            size="sm"
            className="schematic-case-tip__withdrawn-icon"
            aria-hidden
          />
          <span>{model.withdrawnNotice}</span>
        </p>
      ) : null}
      {model.resolvedTeam ? (
        <div className="schematic-case-tip__resolved">
          <TeamCrest
            name={model.resolvedTeam.name}
            logoMediaId={model.resolvedTeam.logoMediaId}
            primaryColor={model.resolvedTeam.primaryColor}
            size="sm"
            className="schematic-case-tip__crest"
          />
          <p className="schematic-case-tip__resolved-name">
            {model.resolvedTeam.name}
          </p>
        </div>
      ) : null}
      {model.origin ? (
        <>
          <div className="schematic-case-tip__rule" aria-hidden="true" />
          <p className="schematic-case-tip__origin">
            <OriginIcon
              size="sm"
              className="schematic-case-tip__origin-icon"
              aria-hidden
            />
            {model.origin.kind === 'from' && model.origin.lead ? (
              <span className="schematic-case-tip__origin-copy">
                <span className="schematic-case-tip__origin-lead">
                  {model.origin.lead}
                </span>{' '}
                <span className="schematic-case-tip__origin-emphasis">
                  {model.origin.text}
                </span>
              </span>
            ) : (
              <span className="schematic-case-tip__origin-copy">
                {model.origin.text}
              </span>
            )}
          </p>
        </>
      ) : null}
      {model.treeProgressionHint ? (
        <>
          {model.subject || model.resolvedTeam || model.origin ? (
            <div className="schematic-case-tip__rule" aria-hidden="true" />
          ) : null}
          <p className="schematic-case-tip__primary">
            {model.treeProgressionHint}
          </p>
        </>
      ) : null}
      {model.action ? (
        <>
          {model.subject ||
          model.resolvedTeam ||
          model.origin ||
          model.treeProgressionHint ? (
            <div className="schematic-case-tip__rule" aria-hidden="true" />
          ) : null}
          <p className="schematic-case-tip__action">{model.action}</p>
        </>
      ) : null}
    </div>
  );
}

function GroupsSchematic({
  schematic,
  t,
  resolutionIndex,
  onActivate,
  groupActions = [],
  placesPerGroup,
}: {
  schematic: StageSchematic;
  t: DynamicTranslate;
  resolutionIndex?: StructureResolutionOccupantIndex | null;
  onActivate?: (place: SchematicCase) => void;
  groupActions?: readonly string[];
  placesPerGroup?: number | null;
}) {
  const { groups, casesByGroupId } = groupsSchematicFromStageSchematic(
    schematic,
    (name) => t('structure:place.group', { name }),
  );

  return (
    <GroupsSchematicView
      groups={groups}
      ariaLabel={t('regulation:schematic.groups', { count: groups.length })}
      seatSummary={
        placesPerGroup == null
          ? undefined
          : (group) => {
              const cases = casesByGroupId.get(group.id) ?? [];
              const { occupied, capacity } = groupSeatCounter(
                group,
                cases,
                placesPerGroup,
              );
              const excess = cases.some((place) => place.excess);
              return t(
                excess
                  ? 'structure:groupPlacement.counterExcess'
                  : 'structure:groupPlacement.counter',
                { occupied, capacity },
              );
            }
      }
      renderSeat={(group, seat) => {
        const place = casesByGroupId.get(group.id)?.[seat];
        if (!place) {
          return undefined;
        }
        return (
          <SlotBox
            c={place}
            t={t}
            resolutionIndex={resolutionIndex}
            onActivate={onActivate}
            groupActions={groupActions}
            formatKind="Groups"
          />
        );
      }}
    />
  );
}

/**
 * Championship = participant pool (same as Swiss on ranks): index is roster
 * order only, not standing — do not render 1…N as league ranks.
 */
function ChampionshipSchematic({
  schematic,
  t,
  resolutionIndex,
}: {
  schematic: StageSchematic;
  t: DynamicTranslate;
  resolutionIndex?: StructureResolutionOccupantIndex | null;
}) {
  const rows = [...schematic.cases].sort(
    (a, b) => (a.formPosition.index ?? 0) - (b.formPosition.index ?? 0),
  );
  // Cases = ExpectedFormParticipants bag projected into N cells (no alimentation zone).
  return (
    <div
      className="regulation-schematic regulation-schematic--championship"
      aria-label={t('regulation:schematic.championship', {
        teams: rows.length,
      })}
    >
      <div className="regulation-schematic__league">
        {rows.map((c, i) => (
          <SlotBox
            key={c.formPosition.index ?? i}
            c={c}
            t={t}
            style={{ width: '100%' }}
            resolutionIndex={resolutionIndex}
            formatKind="Championship"
          />
        ))}
      </div>
    </div>
  );
}

/**
 * Form-path teams the server already computed (resolved names and pending feeds).
 * A team already sitting on a case is shown there, not repeated here.
 */
function SwissExpectedTeams({
  schematic,
  t,
}: {
  schematic: StageSchematic;
  t: DynamicTranslate;
}) {
  const bag = schematic.expectedFormParticipants;
  if (!bag) return null;
  const occupantIds = new Set(
    schematic.cases
      .map((place) => place.assignment?.entryId ?? place.entry?.entryId)
      .filter((id): id is string => !!id),
  );
  const resolved = bag.resolved.filter(
    (row) => row.entry.entryId && !occupantIds.has(row.entry.entryId),
  );
  const pending = bag.pending ?? [];
  if (resolved.length === 0 && pending.length === 0) return null;
  const title = t('regulation:schematic.swissExpected');
  return (
    <section
      className="regulation-schematic__swiss-expected"
      aria-label={title}
    >
      <p className="regulation-schematic__swiss-expected-title">{title}</p>
      <ul className="regulation-schematic__swiss-expected-list">
        {resolved.map((row) => (
          <li
            key={row.entry.entryId}
            className="regulation-schematic__swiss-expected-item"
          >
            {row.entry.displayName?.trim() || row.entry.entryId}
          </li>
        ))}
        {pending.map((feed, index) => (
          <li
            key={`pending-${feed.kind}-${feed.sourceStageId ?? ''}-${feed.pathOrder ?? index}`}
            className="regulation-schematic__swiss-expected-item"
          >
            {feedOriginLabel(feed, t)}
          </li>
        ))}
      </ul>
    </section>
  );
}

/**
 * Swiss ≠ Championship: places are a participant pool (no structural ranks)
 * and the planned round count K is the format's structural signature.
 */
function SwissSchematic({
  schematic,
  t,
  resolutionIndex,
  currentRoundPairs,
  cupPairProductionStates: _cupPairProductionStates,
  onPlaceActivate,
  manualPlacementStages,
}: {
  schematic: StageSchematic;
  t: DynamicTranslate;
  resolutionIndex?: StructureResolutionOccupantIndex | null;
  currentRoundPairs?: SwissCurrentRoundPairs | null;
  cupPairProductionStates?: Readonly<Record<string, CupPairProductionState>>;
  onPlaceActivate?: (place: SchematicCase) => void;
  manualPlacementStages?: readonly ManualPlacementStage[];
}) {
  const rounds = schematic.swissRoundCount ?? null;
  const pairLayout =
    currentRoundPairs != null && currentRoundPairs.pairs.length > 0
      ? currentRoundPairs
      : null;
  const entryLayout =
    pairLayout == null
      ? swissEntryRoundLayout(schematic.cases, schematic.connections)
      : null;

  const renderEntryPairsView = (
    pairs: ReadonlyArray<readonly [SchematicCase, SchematicCase]>,
    exempt: SchematicCase | null,
    ariaLabel: string,
  ) => {
    const pairCasesByGroupId = new Map<
      string,
      readonly [SchematicCase, SchematicCase]
    >(pairs.map((pair, index) => [`pair-${index}`, pair]));
    const groups = [
      ...pairs.map((_, index) => ({
        id: `pair-${index}`,
        name: '',
        capacity: 2,
        entries: [],
      })),
      ...(exempt
        ? [
            {
              id: 'bye',
              name: t('structure:fiche.swissNextRoundPreview.bye'),
              capacity: 1,
              entries: [],
            },
          ]
        : []),
    ];

    return (
      <div
        className="regulation-schematic regulation-schematic--swiss regulation-schematic--swiss-pairs"
        aria-label={ariaLabel}
      >
        <GroupsSchematicView
          groups={groups}
          layout="pairs"
          renderSeat={(group, seat) => {
            if (group.id === 'bye') {
              return seat === 0 && exempt ? (
                <SlotBox
                  c={exempt}
                  t={t}
                  resolutionIndex={resolutionIndex}
                  onActivate={onPlaceActivate}
                  manualPlacementStages={manualPlacementStages}
                  formatKind="Swiss"
                />
              ) : undefined;
            }
            const pair = pairCasesByGroupId.get(group.id);
            const place = pair?.[seat];
            return place ? (
              <SlotBox
                c={place}
                t={t}
                resolutionIndex={resolutionIndex}
                onActivate={onPlaceActivate}
                manualPlacementStages={manualPlacementStages}
                formatKind="Swiss"
              />
            ) : undefined;
          }}
        />
        <SwissExpectedTeams schematic={schematic} t={t} />
      </div>
    );
  };

  if (pairLayout) {
    const { currentRoundNumber, pairs, bye } = pairLayout;

    const ariaLabel =
      rounds != null
        ? t('regulation:schematic.swissCurrentRound', {
            round: currentRoundNumber,
            rounds,
          })
        : t('regulation:schematic.swissCurrentRoundGeneric', {
            round: currentRoundNumber,
          });

    return renderEntryPairsView(pairs, bye ?? null, ariaLabel);
  }

  if (entryLayout != null && entryLayout.pairs.length > 0) {
    const entryAria =
      rounds != null
        ? t('regulation:schematic.swissEntryRound', { rounds })
        : t('regulation:schematic.swissEntryRoundGeneric');
    return renderEntryPairsView(
      entryLayout.pairs,
      entryLayout.exempt,
      entryAria,
    );
  }

  // Legacy roster bag when slots are not yet projected.
  return (
    <div
      className="regulation-schematic regulation-schematic--swiss"
      aria-label={
        rounds
          ? t('regulation:schematic.swiss', { rounds })
          : t('regulation:schematic.swissGeneric')
      }
    >
      <div className="regulation-schematic__swiss-places">
        {schematic.cases.map((c, i) => (
          <SlotBox
            key={c.formPosition.index ?? i}
            c={c}
            t={t}
            resolutionIndex={resolutionIndex}
            onActivate={onPlaceActivate}
            manualPlacementStages={manualPlacementStages}
            formatKind="Swiss"
          />
        ))}
      </div>
      <SwissExpectedTeams schematic={schematic} t={t} />
    </div>
  );
}

/* -- Cup: HTML slot columns + SVG bracket wires, shared pixel geometry. -- */

type CupMetrics = CupLayoutMetrics;

const CUP_MIN_FIT_SCALE = 0.72;

function CupSchematic({
  schematic,
  t,
  terminal,
  competitiveRoundHint,
  cupPairProductionStates,
  resolutionIndex,
  onPlaceActivate,
  manualPlacementStages,
}: {
  schematic: StageSchematic;
  t: DynamicTranslate;
  terminal: boolean;
  competitiveRoundHint?: number | null;
  cupPairProductionStates?: Readonly<Record<string, CupPairProductionState>>;
  resolutionIndex?: StructureResolutionOccupantIndex | null;
  onPlaceActivate?: (place: SchematicCase) => void;
  manualPlacementStages?: readonly ManualPlacementStage[];
}) {
  const roundCount = resolveCupRoundCount(
    schematic.cupShape?.roundCount,
    schematic.cupRoundCount,
    competitiveRoundHint,
    schematic.connections,
    schematic.cases.length,
  );

  const shapedPartition = schematic.cupShape
    ? partitionShapedCupColumns(schematic.cases)
    : null;
  const peeled = shapedPartition ? peelThirdPlaceColumn(shapedPartition) : null;
  const shapedColumns = peeled?.columns ?? shapedPartition;
  const thirdPlaceCases = peeled?.thirdPlaceCases ?? null;
  const partitioned =
    shapedColumns ?? partitionCupRoundCases(schematic.cases, roundCount);
  const fallbackColumns = buildSingleColumnFromSchematic(schematic);
  const multiColumns = partitioned ?? fallbackColumns;
  const columnRoundOrders = shapedColumns
    ? shapedColumns.map((col) => col[0]?.formPosition.roundOrder ?? 0)
    : (multiColumns?.map(
        (col, index) => col[0]?.formPosition.roundOrder ?? index,
      ) ?? []);
  const entryRoundOrder =
    columnRoundOrders.length > 0 ? Math.min(...columnRoundOrders) : 0;
  const multiRoundCount = multiColumns?.length ?? 0;
  const multiLeafCount = multiColumns?.[0]?.length ?? 0;
  const championPairTerminal = cupChampionPairTerminal(multiColumns, terminal);
  const shapedRoundCount =
    competitiveRoundCountFromSchematic(schematic) ?? multiRoundCount;
  const includeRoundHeaders = shapedRoundCount > 1;
  const [density, setDensity] = useState<SchematicDensity>('full');
  const [scale, setScale] = useState(1);
  const [scroll, setScroll] = useState(false);
  const viewportRef = useRef<HTMLDivElement>(null);

  const metrics = cupMetrics(density);
  const hasThirdPlaceBlock =
    thirdPlaceCases != null && thirdPlaceCases.length > 0;
  const naturalSize = multiColumns
    ? measureCupMultiSize(
        multiRoundCount,
        multiLeafCount,
        metrics,
        championPairTerminal,
        hasThirdPlaceBlock,
        includeRoundHeaders,
      )
    : { width: metrics.slotColW, height: metrics.slotH };

  useLayoutEffect(() => {
    const el = viewportRef.current;
    if (!el) return;

    const apply = () => {
      const avail = el.clientWidth;
      // jsdom / first paint: no real width yet — keep full density.
      if (avail < 48) {
        setDensity((prev) => (prev === 'full' ? prev : 'full'));
        setScale((prev) => (prev === 1 ? prev : 1));
        setScroll((prev) => (prev ? false : prev));
        return;
      }
      const sizes: SchematicDensity[] = ['full', 'crest', 'compact'];
      for (const d of sizes) {
        const m = cupMetrics(d);
        const size = multiColumns
          ? measureCupMultiSize(
              multiRoundCount,
              multiLeafCount,
              m,
              championPairTerminal,
              hasThirdPlaceBlock,
              includeRoundHeaders,
            )
          : { width: m.slotColW, height: m.slotH };
        if (size.width <= avail + 1) {
          setDensity((prev) => (prev === d ? prev : d));
          setScale((prev) => (prev === 1 ? prev : 1));
          setScroll((prev) => (prev ? false : prev));
          return;
        }
      }

      const compact = cupMetrics('compact');
      const compactSize = multiColumns
        ? measureCupMultiSize(
            multiRoundCount,
            multiLeafCount,
            compact,
            championPairTerminal,
            hasThirdPlaceBlock,
            includeRoundHeaders,
          )
        : { width: compact.slotColW, height: compact.slotH };
      const raw = avail / compactSize.width;
      setDensity((prev) => (prev === 'compact' ? prev : 'compact'));
      if (raw >= CUP_MIN_FIT_SCALE) {
        const nextScale = Math.min(1, raw);
        setScale((prev) => (prev === nextScale ? prev : nextScale));
        setScroll((prev) => (prev ? false : prev));
      } else {
        setScale((prev) =>
          prev === CUP_MIN_FIT_SCALE ? prev : CUP_MIN_FIT_SCALE,
        );
        setScroll((prev) => (prev ? prev : true));
      }
    };

    apply();
    if (typeof ResizeObserver === 'undefined') {
      return;
    }
    const ro = new ResizeObserver(apply);
    ro.observe(el);
    return () => ro.disconnect();
  }, [
    multiColumns,
    multiRoundCount,
    multiLeafCount,
    hasThirdPlaceBlock,
    schematic.cases.length,
    championPairTerminal,
    includeRoundHeaders,
  ]);

  const body = multiColumns ? (
    <CupMultiRoundSchematic
      columns={multiColumns}
      columnRoundOrders={columnRoundOrders}
      entryRoundOrder={entryRoundOrder}
      connections={schematic.connections}
      feedWires={schematic.feedWires ?? []}
      thirdPlaceCases={thirdPlaceCases}
      competitiveRoundCount={Math.max(roundCount, multiRoundCount)}
      schematic={schematic}
      t={t}
      terminal={terminal}
      density={density}
      metrics={metrics}
      cupPairProductionStates={cupPairProductionStates}
      resolutionIndex={resolutionIndex}
      onPlaceActivate={onPlaceActivate}
      manualPlacementStages={manualPlacementStages}
    />
  ) : (
    <div
      className="regulation-schematic regulation-schematic--cup"
      aria-label={t('regulation:schematic.bracket')}
    />
  );

  const layoutWidth = naturalSize.width * scale;
  const layoutHeight = naturalSize.height * scale;

  return (
    <div
      ref={viewportRef}
      className={
        scroll
          ? 'schematic-cup-fit schematic-cup-fit--scroll'
          : 'schematic-cup-fit'
      }
      data-cup-density={density}
    >
      <div
        className="schematic-cup-fit__scale"
        style={{
          width: layoutWidth,
          height: layoutHeight,
        }}
      >
        <div
          className="schematic-cup-fit__inner"
          style={{
            width: naturalSize.width,
            height: naturalSize.height,
            transform: scale !== 1 ? `scale(${scale})` : undefined,
            transformOrigin: 'top left',
          }}
        >
          {body}
        </div>
      </div>
    </div>
  );
}

function cupChampionPairTerminal(
  columns: (SchematicCase | null)[][] | null | undefined,
  terminal: boolean,
): boolean {
  if (!terminal || !columns?.length) {
    return false;
  }
  const lastCol = columns[columns.length - 1];
  return (lastCol?.length ?? 0) === 2;
}

/**
 * Prefer authoritative round count (API / structure hub / fixtures).
 * Only infer from slot total when it matches a full multi-round tree
 * (14→3, 6→2) — never treat 8 first-round slots as 3 imaginary rounds.
 */
function resolveCupRoundCount(
  cupShapeRoundCount: number | null | undefined,
  cupRoundCount: number | null | undefined,
  roundHint: number | null | undefined,
  connections: SchematicConnection[],
  slotTotal: number,
): number {
  if (cupShapeRoundCount != null && cupShapeRoundCount >= 1) {
    return cupShapeRoundCount;
  }
  if (cupRoundCount != null && cupRoundCount >= 1) {
    return cupRoundCount;
  }
  if (roundHint != null && roundHint >= 1) {
    return roundHint;
  }
  const fromConnections = new Set(connections.map((c) => c.roundOrder)).size;
  if (fromConnections >= 1) {
    return fromConnections;
  }
  return inferFullTreeCupRoundCount(slotTotal) ?? 1;
}

/** Full KO tree only: n = 2^(R+1) − 2 ⇒ R = log2(n+2) − 1. */
function inferFullTreeCupRoundCount(slotTotal: number): number | null {
  if (slotTotal < 2) {
    return null;
  }
  const power = Math.log2(slotTotal + 2);
  if (Number.isInteger(power) && power >= 2) {
    return power - 1;
  }
  return null;
}

/**
 * Classic KO: R rounds ⇒ first round has 2^R slots, then half each round
 * (total slots = 2^(R+1) − 2 when every round has slots).
 * Returns null when the case count does not match that structure.
 */
function slotKeySort(a: SchematicCase, b: SchematicCase): number {
  const keyA = a.formPosition.slotKey ?? '';
  const keyB = b.formPosition.slotKey ?? '';
  return keyA.localeCompare(keyB, undefined, { numeric: true });
}

/** Group cases by schematic roundOrder (shaped cup trees). */
function partitionShapedCupColumns(
  cases: SchematicCase[],
): SchematicCase[][] | null {
  const byOrder = new Map<number, SchematicCase[]>();
  for (const c of cases) {
    const order = c.formPosition.roundOrder;
    if (order == null) {
      continue;
    }
    const list = byOrder.get(order) ?? [];
    list.push(c);
    byOrder.set(order, list);
  }
  const orders = [...byOrder.keys()].sort((a, b) => a - b);
  if (orders.length < 1) {
    return null;
  }
  return orders.map((order) => (byOrder.get(order) ?? []).sort(slotKeySort));
}

function partitionCupRoundCases(
  cases: SchematicCase[],
  roundCount: number,
): (SchematicCase | null)[][] | null {
  if (roundCount < 1 || cases.length === 0) {
    return null;
  }

  const firstRoundSlots = 2 ** roundCount;
  const allRoundsSlots = 2 * firstRoundSlots - 2;

  if (cases.length === allRoundsSlots) {
    const columns: (SchematicCase | null)[][] = [];
    let offset = 0;
    let size = firstRoundSlots;
    for (let r = 0; r < roundCount; r += 1) {
      columns.push(cases.slice(offset, offset + size));
      offset += size;
      size /= 2;
    }
    return columns;
  }

  if (cases.length === firstRoundSlots) {
    const columns: (SchematicCase | null)[][] = [cases];
    let size = firstRoundSlots / 2;
    for (let r = 1; r < roundCount; r += 1) {
      columns.push(Array.from({ length: size }, () => null));
      size /= 2;
    }
    return columns;
  }

  return null;
}

/** Domain label from a schematic connection — never invent ordinals. */
function labelFromConnection(
  conn: SchematicConnection | undefined,
): PairLabel | null {
  if (!conn) {
    return null;
  }
  if (conn.pairKey?.trim()) {
    return { pairKey: conn.pairKey.trim() };
  }
  return null;
}

/**
 * Read-model structural relation for two leaves — never invent from case order.
 */
function connectionForLeaves(
  roundConns: SchematicConnection[],
  caseA: SchematicCase | null,
  caseB: SchematicCase | null,
): SchematicConnection | undefined {
  const fixtureId = caseA?.formPosition.fixtureId;
  if (fixtureId && fixtureId === caseB?.formPosition.fixtureId) {
    const byFixture = roundConns.find((c) => c.fixtureId === fixtureId);
    if (byFixture) {
      return byFixture;
    }
  }
  const keyA = caseA?.formPosition.slotKey;
  const keyB = caseB?.formPosition.slotKey;
  if (!keyA || !keyB) {
    return undefined;
  }
  return roundConns.find(
    (c) =>
      (c.slotAKey === keyA && c.slotBKey === keyB) ||
      (c.slotAKey === keyB && c.slotBKey === keyA),
  );
}

function PairOrdinalText({
  label,
  x,
  y,
  textAnchor = 'start',
  productionState,
  density,
  wireStartX,
  junctionX,
}: {
  label: PairLabel;
  x: number;
  y: number;
  textAnchor?: 'start' | 'middle' | 'end';
  productionState?: CupPairOrdinalState;
  density: SchematicDensity;
  wireStartX: number;
  junctionX: number;
}) {
  const shortLabel = cupSchematicPairOrdinalShortLabel(label.pairKey);
  const fontTier = cupPairOrdinalFontTier(
    density,
    shortLabel,
    junctionX,
    wireStartX,
  );
  return (
    <text
      x={x}
      y={y}
      textAnchor={textAnchor}
      dominantBaseline="middle"
      className={[
        'schematic-cup__pair-ordinal',
        fontTier === 'compactTight'
          ? 'schematic-cup__pair-ordinal--compact-tight'
          : '',
      ]
        .filter(Boolean)
        .join(' ')}
      data-production-state={productionState}
      aria-label={label.pairKey}
    >
      <title>{label.pairKey}</title>
      {shortLabel}
    </text>
  );
}

function pairProductionState(
  label: PairLabel,
  states?: Readonly<Record<string, CupPairProductionState>>,
): CupPairProductionState | undefined {
  if (!states) {
    return undefined;
  }
  return states[label.pairKey];
}

function resolvePairOrdinalState(
  conn: SchematicConnection | undefined,
  label: PairLabel,
  states?: Readonly<Record<string, CupPairProductionState>>,
): CupPairOrdinalState | undefined {
  if (conn?.fixtureId) {
    return 'materialized';
  }
  return pairProductionState(label, states);
}

function CupMultiRoundSchematic({
  columns,
  columnRoundOrders,
  entryRoundOrder,
  connections,
  feedWires,
  thirdPlaceCases,
  competitiveRoundCount,
  schematic,
  t,
  terminal,
  density,
  metrics: m,
  cupPairProductionStates,
  resolutionIndex,
  onPlaceActivate,
  manualPlacementStages,
}: {
  columns: (SchematicCase | null)[][];
  columnRoundOrders: number[];
  entryRoundOrder: number;
  connections: SchematicConnection[];
  feedWires: readonly SchematicFeedWire[];
  thirdPlaceCases: SchematicCase[] | null;
  competitiveRoundCount: number;
  schematic: StageSchematic;
  t: DynamicTranslate;
  terminal: boolean;
  density: SchematicDensity;
  metrics: CupMetrics;
  cupPairProductionStates?: Readonly<Record<string, CupPairProductionState>>;
  resolutionIndex?: StructureResolutionOccupantIndex | null;
  onPlaceActivate?: (place: SchematicCase) => void;
  manualPlacementStages?: readonly ManualPlacementStage[];
}) {
  const shapedRoundCount =
    competitiveRoundCountFromSchematic(schematic) ?? competitiveRoundCount;
  const showRoundHeaders = shapedRoundCount > 1;
  const headerOffset = showRoundHeaders ? m.roundHeaderH : 0;

  const columnLabels = useMemo(() => {
    if (!showRoundHeaders) {
      return [];
    }
    return columnRoundOrders.map((roundOrder, col) => {
      const sample = columns[col]?.find((c) => c != null);
      return displayCupRoundLabel(
        {
          competitiveRoundCount: shapedRoundCount,
          cupTreeRoundNumber: roundOrder + 1,
          storedRoundName: sample?.formPosition.roundName,
        },
        t,
      );
    });
  }, [columnRoundOrders, columns, shapedRoundCount, showRoundHeaders, t]);

  const columnYs = useMemo(
    () => cupColumnYsWithHeaderOffset(columns, m, showRoundHeaders),
    [columns, m, showRoundHeaders],
  );
  const leafCount = columns[0]?.length ?? 0;
  if (leafCount < 1 || (leafCount > 1 && leafCount % 2 !== 0)) {
    return (
      <div
        className="regulation-schematic regulation-schematic--cup"
        aria-label={t('regulation:schematic.bracket')}
      />
    );
  }

  const roundCount = competitiveRoundCount;
  const pairCount = Math.max(1, Math.ceil(leafCount / 2));
  const pairSpan = 2 * m.slotH + m.pairGap;
  const mainBracketHeight =
    leafCount === 1
      ? m.slotH
      : pairCount * pairSpan + (pairCount - 1) * m.groupGap;
  const thirdPlaceExtra =
    thirdPlaceCases && thirdPlaceCases.length > 0
      ? measureThirdPlaceBlockHeight(m)
      : 0;
  const height = headerOffset + mainBracketHeight + thirdPlaceExtra;
  const showTrophy = cupChampionPairTerminal(columns, terminal);
  const finalColIndex = columns.length - 1;
  const thirdPlaceLayout =
    thirdPlaceCases && thirdPlaceCases.length > 0
      ? buildThirdPlaceLayout(
          thirdPlaceCases,
          finalColIndex,
          headerOffset + mainBracketHeight,
          m,
        )
      : null;
  const thirdPlaceConn = connections.find(
    (c) =>
      c.slotAKey?.startsWith('PF-') ||
      c.slotBKey?.startsWith('PF-') ||
      c.pairKey?.startsWith('PF-'),
  );

  const connectionsByRound = new Map<number, SchematicConnection[]>();
  for (const conn of connections) {
    const list = connectionsByRound.get(conn.roundOrder) ?? [];
    list.push(conn);
    connectionsByRound.set(conn.roundOrder, list);
  }

  const lastCol = columns.length - 1;
  const lastYs = columnYs[lastCol] ?? [];
  const lastWireEndX = cupTerminalWireEndX(lastCol, m);
  const trophySize = 20;
  const trophyLeft = lastWireEndX + 6;
  const trophyTop =
    lastYs.length >= 2
      ? (lastYs[0]! + lastYs[lastYs.length - 1]!) / 2 - trophySize / 2
      : height / 2 - trophySize / 2;
  const width = lastWireEndX + (showTrophy ? trophySize + 12 : 0);

  const bracketAriaLabel =
    showRoundHeaders && columnLabels.length > 0
      ? t('regulation:schematic.bracketRoundNames', {
          names: columnLabels.join(', '),
        })
      : t('regulation:schematic.bracketRounds', {
          rounds: roundCount,
        });

  const thirdPlaceHeaderLabel = displayCupRoundLabel(
    {
      competitiveRoundCount: shapedRoundCount,
      cupTreeRoundNumber: 0,
    },
    t,
  );

  return (
    <div
      className="regulation-schematic regulation-schematic--cup"
      aria-label={bracketAriaLabel}
    >
      <div
        className={`schematic-cup schematic-cup--multi schematic-cup--${density}`}
        data-cup-density={density}
        style={{ height, width }}
      >
        {columns.map((colCases, col) => {
          const ys = columnYs[col] ?? [];
          const left = col * (m.slotColW + m.colGap);
          return (
            <div
              key={`col-${col}`}
              className="schematic-cup__round"
              style={{ left, width: m.slotColW, height }}
            >
              {showRoundHeaders && columnLabels[col] ? (
                <p
                  className="schematic-cup__round-header"
                  title={columnLabels[col]}
                  aria-label={columnLabels[col]}
                >
                  {columnLabels[col]}
                </p>
              ) : null}
              {colCases.map((c, i) => {
                const y = ys[i];
                if (y == null) {
                  return null;
                }
                return (
                  <SlotBox
                    key={`c-${col}-${i}`}
                    c={c}
                    t={t}
                    ghost={!c}
                    density={density}
                    onActivate={
                      onPlaceActivate && c && isSchematicPlacePlaceable(c)
                        ? onPlaceActivate
                        : undefined
                    }
                    resolutionIndex={resolutionIndex}
                    manualPlacementStages={manualPlacementStages}
                    cupEntryRoundOrder={entryRoundOrder}
                    formatKind="Cup"
                    style={{
                      position: 'absolute',
                      top: y - m.slotH / 2,
                      left: 0,
                      right: 0,
                      height: m.slotH,
                      minHeight: 0,
                      marginBottom: 0,
                    }}
                  />
                );
              })}
            </div>
          );
        })}

        {thirdPlaceLayout ? (
          <>
            <p
              className={
                showRoundHeaders
                  ? 'schematic-cup__round-header schematic-cup__round-header--third-place'
                  : 'schematic-cup__third-place-label'
              }
              style={{
                left: thirdPlaceLayout.left,
                top: showRoundHeaders
                  ? thirdPlaceLayout.blockTop - m.roundHeaderH
                  : thirdPlaceLayout.blockTop - 22,
                width: thirdPlaceLayout.width,
              }}
              title={thirdPlaceHeaderLabel}
              aria-label={thirdPlaceHeaderLabel}
            >
              {thirdPlaceHeaderLabel}
            </p>
            {thirdPlaceLayout.cases.map((c, i) => {
              const y = thirdPlaceLayout.ys[i];
              if (y == null) {
                return null;
              }
              return (
                <SlotBox
                  key={`pf-${c.formPosition.slotKey ?? i}`}
                  c={c}
                  t={t}
                  ghost={false}
                  density={density}
                  resolutionIndex={resolutionIndex}
                  manualPlacementStages={manualPlacementStages}
                  cupEntryRoundOrder={entryRoundOrder}
                  formatKind="Cup"
                  style={{
                    position: 'absolute',
                    top: y - m.slotH / 2,
                    left: thirdPlaceLayout.left,
                    width: m.slotColW,
                    height: m.slotH,
                    minHeight: 0,
                    marginBottom: 0,
                  }}
                />
              );
            })}
          </>
        ) : null}

        <svg
          className="schematic-cup__wires schematic-cup__wires--overlay"
          width={width}
          height={height}
          viewBox={`0 0 ${width} ${height}`}
          aria-hidden="true"
        >
          {feedWires
            .filter((wire) => wire.outcome !== 'Loser')
            .map((wire) => {
              const target = resolveFeedWireTargetAnchor(
                columns,
                columnYs,
                wire.targetSlotKey,
                m,
                thirdPlaceLayout,
              );
              const source = resolveFeedWireSourceAnchor(
                connections,
                columns,
                columnYs,
                wire.sourcePairKey,
                m,
              );
              const sourceCol = resolveFeedWireSourceColumn(
                connections,
                columns,
                wire.sourcePairKey,
              );
              if (!target || !source || sourceCol == null) {
                return null;
              }
              const sourceYs = columnYs[sourceCol] ?? [];
              const sourceTerminalTrophy =
                sourceCol === lastCol && showTrophy && sourceYs.length === 2;
              const junctionX = cupPairJunctionX(
                sourceCol,
                lastCol,
                m,
                sourceTerminalTrophy,
              );
              return (
                <path
                  key={`${wire.sourcePairKey}-${wire.targetSlotKey}-${wire.outcome}`}
                  d={buildOrthoFeedWirePath(source, target, junctionX)}
                  className="schematic-cup__feed-wire"
                  data-feed-outcome={wire.outcome}
                  aria-hidden="true"
                />
              );
            })}
          {columns.map((colCases, col) => {
            const ys = columnYs[col] ?? [];
            const xWire = cupSlotWireStartX(col, m);
            const roundOrder = columnRoundOrders[col] ?? col;
            const roundConns =
              connectionsByRound.get(roundOrder) ??
              connectionsByRound.get(col) ??
              [];
            const isLastCol = col === lastCol;
            const terminalSinglePair =
              isLastCol && showTrophy && ys.length === 2;
            const xMid = cupPairJunctionX(col, lastCol, m, terminalSinglePair);
            return (
              <g key={`wire-col-${col}`}>
                {Array.from({ length: ys.length / 2 }, (_, pair) => {
                  const caseA = colCases[pair * 2] ?? null;
                  const caseB = colCases[pair * 2 + 1] ?? null;
                  const conn = connectionForLeaves(roundConns, caseA, caseB);
                  if (!conn) {
                    return null;
                  }
                  const y1 = ys[pair * 2]!;
                  const y2 = ys[pair * 2 + 1]!;
                  const mid = (y1 + y2) / 2;
                  const label = labelFromConnection(conn);
                  const exitEndX = cupPairWireExitEndX(
                    col,
                    lastCol,
                    m,
                    terminalSinglePair,
                  );
                  const outgoingSegment = ` M ${xMid} ${mid} H ${exitEndX}`;
                  return (
                    <g key={`w-${col}-${pair}`}>
                      <path
                        d={`M ${xWire} ${y1} H ${xMid} M ${xWire} ${y2} H ${xMid} M ${xMid} ${y1} V ${y2}${outgoingSegment}`}
                        className="schematic-cup__wire-line"
                      />
                      {label ? (
                        <PairOrdinalText
                          label={label}
                          x={cupPairOrdinalAnchorX(xMid)}
                          y={mid}
                          textAnchor="end"
                          density={density}
                          wireStartX={xWire}
                          junctionX={xMid}
                          productionState={resolvePairOrdinalState(
                            conn,
                            label,
                            cupPairProductionStates,
                          )}
                        />
                      ) : null}
                    </g>
                  );
                })}
              </g>
            );
          })}
          {thirdPlaceLayout && thirdPlaceConn ? (
            <g key="wire-third-place">
              {(() => {
                const ys = thirdPlaceLayout.ys;
                const pfColumnLeft = thirdPlaceLayout.left;
                const xWire = pfColumnLeft + m.slotColW + CUP_SLOT_WIRE_INSET;
                const exitEndX =
                  pfColumnLeft + m.slotColW + m.colGap - CUP_SLOT_WIRE_INSET;
                const xMid = exitEndX - cupPairExitWireLength(m);
                const y1 = ys[0]!;
                const y2 = ys[1]!;
                const mid = (y1 + y2) / 2;
                const label = labelFromConnection(thirdPlaceConn);
                return (
                  <>
                    <path
                      d={`M ${xWire} ${y1} H ${xMid} M ${xWire} ${y2} H ${xMid} M ${xMid} ${y1} V ${y2} M ${xMid} ${mid} H ${exitEndX}`}
                      className="schematic-cup__wire-line"
                    />
                    {label ? (
                      <PairOrdinalText
                        label={label}
                        x={cupPairOrdinalAnchorX(xMid)}
                        y={mid}
                        textAnchor="end"
                        density={density}
                        wireStartX={xWire}
                        junctionX={xMid}
                        productionState={resolvePairOrdinalState(
                          thirdPlaceConn,
                          label,
                          cupPairProductionStates,
                        )}
                      />
                    ) : null}
                  </>
                );
              })()}
            </g>
          ) : null}
        </svg>

        {showTrophy ? (
          <span
            className="schematic-cup__trophy schematic-cup__trophy--absolute"
            style={{
              left: trophyLeft,
              top: trophyTop,
              width: trophySize,
              height: trophySize,
            }}
            aria-hidden="true"
          >
            <TrophyIcon size="md" strokeWidth={1.75} />
          </span>
        ) : null}
      </div>
    </div>
  );
}

/**
 * Orders bracket leaves by real first-round pairings (match number order),
 * appending unpaired cases in their original order. No pairing is invented.
 */
function orderLeafCases(
  cases: SchematicCase[],
  firstRoundConnections: SchematicConnection[],
): SchematicCase[] {
  if (firstRoundConnections.length === 0) return cases;

  const bySlotKey = new Map<string, SchematicCase>();
  const byFixtureSide = new Map<string, SchematicCase>();
  for (const c of cases) {
    if (c.formPosition.slotKey) bySlotKey.set(c.formPosition.slotKey, c);
    if (c.formPosition.fixtureId && c.formPosition.side) {
      byFixtureSide.set(
        `${c.formPosition.fixtureId}|${c.formPosition.side}`,
        c,
      );
    }
  }

  const ordered: SchematicCase[] = [];
  const used = new Set<SchematicCase>();
  const sorted = [...firstRoundConnections].sort((a, b) => {
    const byMatch = a.matchNumber - b.matchNumber;
    if (byMatch !== 0) {
      return byMatch;
    }
    return compareBracketPairKeys(a.pairKey ?? '', b.pairKey ?? '');
  });
  for (const conn of sorted) {
    const a =
      (conn.slotAKey ? bySlotKey.get(conn.slotAKey) : undefined) ??
      (conn.fixtureId ? byFixtureSide.get(`${conn.fixtureId}|A`) : undefined);
    const b =
      (conn.slotBKey ? bySlotKey.get(conn.slotBKey) : undefined) ??
      (conn.fixtureId ? byFixtureSide.get(`${conn.fixtureId}|B`) : undefined);
    if (!a || !b || used.has(a) || used.has(b)) continue;
    ordered.push(a, b);
    used.add(a);
    used.add(b);
  }

  if (ordered.length === 0) return cases;
  for (const c of cases) {
    if (!used.has(c)) ordered.push(c);
  }
  return ordered;
}

function buildSingleColumnFromSchematic(
  schematic: StageSchematic,
): (SchematicCase | null)[][] | null {
  const roundOrders = [
    ...new Set(schematic.connections.map((c) => c.roundOrder)),
  ].sort((a, b) => a - b);
  const firstRoundOrder = roundOrders[0] ?? 0;
  const ordered = orderLeafCases(
    schematic.cases,
    schematic.connections.filter((c) => c.roundOrder === firstRoundOrder),
  );
  if (ordered.length < 1) {
    return null;
  }
  return [ordered];
}

function cupSchematicHiddenWinnerFeedLabel(
  c: SchematicCase,
  entryRoundOrder: number,
  t: DynamicTranslate,
): string | null {
  const roundOrder = c.formPosition.roundOrder ?? 0;
  if (roundOrder <= entryRoundOrder) {
    return null;
  }
  const feed = c.feedOrigin;
  if (feed?.kind !== 'Progression' || feed.outcome === 'Loser') {
    return null;
  }
  const occupant =
    c.assignment?.displayName?.trim() ||
    c.assignment?.shortName?.trim() ||
    c.entry?.displayName?.trim() ||
    null;
  if (occupant) {
    return null;
  }
  return feedOriginLabel(feed, t);
}

/**
 * Structure projection: resolved participant is case primary for all feeds.
 * Qual/Prog path stays on the case only when unresolved; provenance in tooltip when resolved.
 */
function structureCaseLabels(
  c: SchematicCase,
  t: DynamicTranslate,
): { primary: string | null; secondary: string | null } {
  const occupant =
    c.assignment?.displayName?.trim() ||
    c.assignment?.shortName?.trim() ||
    c.entry?.displayName?.trim() ||
    null;
  const feed = c.feedOrigin;

  if (!feed) {
    return { primary: occupant, secondary: null };
  }

  // Direct = occupant identity, not a concurrent construction rule.
  if (feed.kind === 'Direct') {
    return { primary: occupant, secondary: null };
  }

  // Draw: Published Slot WhoFeeds on Cup places.
  // Provenance after materialization — occupant primary; tip = placed by draw.
  if (feed.kind === 'Draw') {
    if (occupant) {
      return { primary: occupant, secondary: null };
    }
    return { primary: feedOriginLabel(feed, t), secondary: null };
  }

  // Qualification / Progression — occupant primary when resolved.
  if (occupant) {
    return { primary: occupant, secondary: null };
  }
  return {
    primary: feedOriginLabel(feed, t),
    secondary: null,
  };
}

function feedOriginLabel(
  origin: SchematicFeedOrigin,
  t: DynamicTranslate,
): string {
  switch (origin.kind) {
    case 'Qualification': {
      const mode = (origin.selectionMode ?? 'Position') as SelectionMode;
      const value = origin.selectionValue ?? 1;
      const place =
        value === 1
          ? t('structure:fiche.rule.placeFirst')
          : t('structure:fiche.rule.placeNth', { value });
      if (origin.groupName) {
        return t('structure:fiche.rule.groupPosition', {
          place,
          group: origin.groupName,
        });
      }
      if (origin.rankingScope === 'AcrossGroups') {
        return t('structure:fiche.rule.acrossPosition', { place });
      }
      if (mode === 'Top') {
        return t('structure:fiche.rule.selectionTop', { value });
      }
      return t('structure:fiche.rule.overallPosition', { place });
    }
    case 'Progression': {
      const outcome =
        origin.outcome === 'Loser'
          ? t('structure:fiche.rule.loser', { count: 1 })
          : t('structure:fiche.rule.winner', { count: 1 });
      const pair = origin.sourcePairKey?.trim();
      if (pair) {
        return t('structure:fiche.rule.outcomeOfPair', { outcome, pair });
      }
      if (origin.sourceFixtureNumber != null) {
        return `${outcome} · ${t('structure:fiche.rule.matchNumber', {
          n: origin.sourceFixtureNumber,
        })}`;
      }
      return outcome;
    }
    case 'Direct':
      return t('structure:entries.originAffectation');
    case 'Draw':
      return t('structure:fiche.tiles.tirage');
    default:
      return origin.kind;
  }
}
